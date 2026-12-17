using System.Collections.Generic;
using Pathfinding;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Builds the maze from MazeData using modular pieces, or just someplain cubes if none get assigned),
/// It'll then create spawn point objects for the rest of the students to use.
///
/// Wall/pillar prefabs are auto-measured: the builder recenters them, aligns the wall's long side
/// along its edge, and adds a collider if the prefab has none. So pivot/orientation quirks of an
/// asset pack mostly do not matter. Keep this object's Transform at position anything, rotation 0, scale 1.
public class MazeBuilder : MonoBehaviour
{
    [SerializeField] MazeSettings settings;

    [Header("Dimensions (world units)")]
    [SerializeField] float cellSize = 4f;
    [SerializeField] bool buildCeiling = false;
    [Tooltip("Used only when no wall prefab is assigned.")]
    [SerializeField] float fallbackWallHeight = 3f;
    [SerializeField] float fallbackWallThickness = 0.4f;

    [Header("Pack pieces (leave empty to use plain cubes)")]
    [SerializeField] GameObject wallPrefab;
    [SerializeField] GameObject pillarPrefab; // hides seams where walls meet
    [SerializeField] GameObject floorPrefab;
    [SerializeField] GameObject[] floorDebrisPrefabs; // Drag the prefabs from the pack here
    [Range(0f, 1f)]
    [SerializeField] float debrisSpawnChance = 0.35f;
    [SerializeField] GameObject torchPrefab;

    [Header("Materials (assign URP/Lit materials)")]
    [SerializeField] Material floorMaterial;
    [SerializeField] Material wallMaterial;     // cube fallback only
    [Tooltip("Solid stone tint for generated ceilings; the palette texture is not used.")]
    [SerializeField] Color ceilingColor = new Color(0.42f, 0.39f, 0.33f);

    [Header("Torches")]
    [SerializeField] float torchHeight = 1.8f;
    [Tooltip("Rotate the torch model if it faces the wrong way (try 90, 180, 270).")]
    [SerializeField] float torchYawOffset = 0f;
    [SerializeField] bool addTorchLight = true;
    [SerializeField] float torchLightRange = 7f;
    [SerializeField] float torchLightIntensity = 2f;
    [SerializeField] Color torchLightColor = new Color(1f, 0.6f, 0.25f);

    [Header("Special room lights")]
    [SerializeField] bool spawnRoomLights = true;
    [SerializeField] float roomLightIntensity = 2f;

    [Header("Special room markers")]
    [Tooltip("Glowing frame on the floor of special rooms. Emission ignores how dark the room is.")]
    [SerializeField] bool showRoomMarkers = true;
    [Tooltip("Raise this if fog or dark lighting hides the marker.")]
    [SerializeField] float markerGlow = 3f;
    [Tooltip("Colored boxes around special rooms in the Scene view only (never shown in the game).")]
    [SerializeField] bool drawRoomGizmos = true;

    [Header("Hallway appearance")]
    [SerializeField] Color hallwayFloorTint = new Color(0.78f, 0.78f, 0.82f);
    [SerializeField] Color hallwayWallTint = new Color(0.86f, 0.86f, 0.9f);

    [Header("Room dressing, props per special room type")]
    [SerializeField] List<RoomDressing> roomDressings = new List<RoomDressing>();

    [Header("Room profiles (props, upgrades, and mobs per room type)")]
    [Tooltip("One RoomProfile asset per room type. A profile's props replace the old Room Dressings list for that type.")]
    [SerializeField] List<RoomProfile> roomProfiles = new List<RoomProfile>();

    [Header("End node (the exit)")]
    [Tooltip("Scene loaded when the player reaches the exit.")]
    [SerializeField] string exitSceneName = "WinScreen";
    [Tooltip("Optional: a doorway or rope prefab. Leave empty for a glowing golden doorway built from cubes.")]
    [SerializeField] GameObject exitPrefab;
    [Tooltip("Place the prefab in the middle of the room (e.g. a rope from the ceiling) instead of against the back wall (a doorway).")]
    [SerializeField] bool exitAtCenter = false;
    [Tooltip("Additional yaw adjustment after the door is aligned toward the incoming route.")]
    [SerializeField] float exitYawOffset = 0f;
    [SerializeField] Color exitColor = new Color(1f, 0.78f, 0.2f);
    [SerializeField] float exitGlow = 3f;

    [Header("Exit spotlight")]
    [SerializeField] Color exitSpotlightColor = new Color(0.55f, 0.82f, 1f);
    [Min(0.1f)] [SerializeField] float exitSpotlightIntensity = 10f;
    [Min(0.1f)] [SerializeField] float exitSpotlightRangeMultiplier = 3f;
    [Range(20f, 120f)] [SerializeField] float exitSpotlightAngle = 45f;

    [Header("Spawn points")]
    [SerializeField] float playerSpawnHeight = 1f;
    [SerializeField] Transform playerToSpawn;

    public MazeData Data { get; private set; }
    public int CurrentSeed { get; private set; }
    public bool IsBuilt { get; private set; }


    public IReadOnlyList<MazeHallway> Hallways => hallways;
    readonly List<MazeHallway> hallways = new List<MazeHallway>();
    // The exit trigger at the End node (null until the maze is built). Look at MazeExit
    public MazeExit Exit { get; private set; }
    // Fires after the maze and all spawn points exist (also fires again on every regenerate).
    public event System.Action<MazeBuilder> MazeBuilt;

    class Fitted
    {
        public GameObject Prefab;
        public Quaternion Rot = Quaternion.identity;
        public Vector3 Offset;   // local position that centers the model on the wrapper, bottom at y = 0
        public Vector3 Size;     // size after alignment (x = length, z = thickness for walls)
        public bool HasCollider;
    }

    Fitted wallFit, pillarFit, floorFit;
    readonly Dictionary<GameObject, Fitted> fitCache = new Dictionary<GameObject, Fitted>();
    Material ceilingMaterial;
    Material exitSpotlightLensMaterial;
    Material exitSpotlightBeamMaterial;
    Mesh exitSpotlightBeamMesh;
    readonly List<Material> exitGlowMaterials = new List<Material>();
    int obstaclesLayer = -1;
    float wallHeight, wallThickness;
    readonly Dictionary<SpawnType, List<MazeSpawnPoint>> pointsByType = new Dictionary<SpawnType, List<MazeSpawnPoint>>();

    void Start() { Generate(); }

    void ReturnToExitScene(MazeExit exit)
    {
        GameOverController.isGameOver = false;
        TitleScreenUI.isReturningFromPause = false;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(exitSceneName);
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        Generate(settings.useRandomSeed ? Random.Range(int.MinValue, int.MaxValue) : settings.seed);
    }

    public void Generate(int seed)
    {
        Clear();
        obstaclesLayer = LayerMask.NameToLayer("Obstacles");
        if (obstaclesLayer < 0)
            Debug.LogError("The 'Obstacles' layer is missing; generated walls and pillars cannot block A* paths.", this);

        CurrentSeed = seed;
        Data = MazeGenerator.Generate(settings, seed);
        Debug.Log(Data.ToAscii());

        MeasurePieces();
        Build();
        CreateExit();
        DressRooms(seed);
        CreateSpawnPoints(MazeSpawnPlanner.Plan(Data, settings, seed, GuardCounts()));
        CreateHallways();
        SpawnPlayer();

        if (AstarPath.active != null)
            AstarPath.active.Scan();

        IsBuilt = true;
        MazeBuilt?.Invoke(this);
        Debug.Log($"Maze generated. Seed {seed}, {Data.Width}x{Data.Height}, {CountPoints()} spawn points.");
    }

    // ===== Public API for teammates

    public Vector3 CellToWorld(Vector2Int c) =>
        transform.position + new Vector3(c.x * cellSize, 0f, c.y * cellSize);

    public Vector2Int WorldToCell(Vector3 w)
    {
        Vector3 local = w - transform.position;
        return new Vector2Int(Mathf.RoundToInt(local.x / cellSize), Mathf.RoundToInt(local.z / cellSize));
    }

    public IReadOnlyList<MazeSpawnPoint> GetSpawnPoints(SpawnType type)
    {
        List<MazeSpawnPoint> list;
        if (pointsByType.TryGetValue(type, out list)) return list;
        return System.Array.Empty<MazeSpawnPoint>();
    }

    public MazeSpawnPoint GetFirst(SpawnType type)
    {
        var list = GetSpawnPoints(type);
        return list.Count > 0 ? list[0] : null;
    }

    /// Runs the callback now if the maze is ready, otherwise once when it is.
    public void RunWhenBuilt(System.Action<MazeBuilder> callback)
    {
        if (IsBuilt) { callback(this); return; }
        System.Action<MazeBuilder> handler = null;
        handler = m => { MazeBuilt -= handler; callback(m); };
        MazeBuilt += handler;
    }

    // ===== Measuring pieces

    void MeasurePieces()
    {
        fitCache.Clear();
        wallFit = wallPrefab != null ? Measure(wallPrefab, true) : null;
        pillarFit = pillarPrefab != null ? Measure(pillarPrefab, false) : null;
        floorFit = floorPrefab != null ? Measure(floorPrefab, false) : null;
        wallHeight = wallFit != null ? wallFit.Size.y : fallbackWallHeight;
        wallThickness = wallFit != null ? wallFit.Size.z : fallbackWallThickness;

        if (wallFit != null)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(cellSize / wallFit.Size.x));
            Debug.Log($"Wall piece: length {wallFit.Size.x:F2}, height {wallFit.Size.y:F2}, thickness {wallFit.Size.z:F2}. " +
                      $"Cell size {cellSize} -> {n} piece(s) per edge, stretched x{cellSize / (n * wallFit.Size.x):F2}. " +
                      "Set cell size to a multiple of the piece length for no stretching.");
        }
    }

    Fitted Measure(GameObject prefab, bool alignLongSideToX)
    {
        var tmp = Instantiate(prefab, Vector3.zero, Quaternion.identity);

        Bounds b = default(Bounds);
        bool found = false;
        foreach (var r in tmp.GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue; // skip particles, trails
            if (!found) { b = r.bounds; found = true; } else b.Encapsulate(r.bounds);
        }

        DestroyImmediate(tmp);
        if (!found)
        {
            Debug.LogWarning($"{prefab.name} has no mesh renderer, so it is placed without auto-fitting.");
            return null;
        }


        var f = new Fitted { Prefab = prefab, HasCollider = prefab.GetComponentInChildren<Collider>(true) != null };
        Vector3 size = b.size, center = b.center;
        if (alignLongSideToX && size.z > size.x)
        {
            f.Rot = Quaternion.Euler(0f, 90f, 0f);
            center = f.Rot * center;
            size = new Vector3(size.z, size.y, size.x);
        }
        f.Size = size;
        f.Offset = new Vector3(-center.x, -(center.y - size.y * 0.5f), -center.z);
        return f;
    }

    GameObject PlaceFitted(Fitted f, string name, Vector3 pos, float yaw, Vector3 scale, bool obstacle = false)
    {
        var wrapper = new GameObject(name);
        wrapper.transform.SetParent(transform);
        wrapper.transform.position = pos;
        wrapper.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        wrapper.transform.localScale = scale;

        var inst = Instantiate(f.Prefab, wrapper.transform);
        inst.transform.localPosition = f.Offset;
        inst.transform.localRotation = f.Rot;

        if (!f.HasCollider)
        {
            var box = wrapper.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, f.Size.y * 0.5f, 0f);
            box.size = f.Size;
        }
        if (obstacle) SetObstacleLayer(wrapper);
        return wrapper;
    }

    // ===== Building geometry

    void Build()
    {
        var rng = new System.Random(CurrentSeed);
        if (buildCeiling && floorMaterial != null)
            ceilingMaterial = FlatMaterial(floorMaterial, ceilingColor, Color.black);

        foreach (var cell in Data.AllCells())
        {
            Vector3 center = CellToWorld(cell.Pos);
            GameObject floor;

            if (floorFit != null)
            {
                // Scales the modular floor tiles to match cellSize, and rotate randomly 90 degrees (0, 90, 180, 270)
                float yaw = rng.Next(4) * 90f;
                Vector3 scale = new Vector3(cellSize / floorFit.Size.x, 1f, cellSize / floorFit.Size.z);
                floor = PlaceFitted(floorFit, "Floor", center, yaw, scale);
            } else
            {
                // If there is no prefab, default to cubes
                floor = Cube("Floor", center + Vector3.down * 0.1f, new Vector3(cellSize, 0.2f, cellSize), floorMaterial);
            }
            bool isHallway = cell.Type == RoomType.Hallway;
            Tint(floor, isHallway ? hallwayFloorTint : RoomColor(cell.Type));
            if (showRoomMarkers && cell.Type != RoomType.Normal && !isHallway)
                BuildRoomMarker(center, cell.Type, floor);

            if (cell.Type == RoomType.Normal && floorDebrisPrefabs != null && floorDebrisPrefabs.Length > 0) {DecorateFloor(center, rng);}

            if (buildCeiling)
                Cube("Ceiling", center + Vector3.up * (wallHeight + 0.1f), new Vector3(cellSize, 0.2f, cellSize), ceilingMaterial);

            // Each shared wall is built once: North/East always, South/West only on the outer edge.
            if (cell.Walls.HasFlag(Walls.North)) BuildWall(cell, 0);
            if (cell.Walls.HasFlag(Walls.East)) BuildWall(cell, 1);
            if (cell.Pos.y == 0 && cell.Walls.HasFlag(Walls.South)) BuildWall(cell, 2);
            if (cell.Pos.x == 0 && cell.Walls.HasFlag(Walls.West)) BuildWall(cell, 3);

            if (spawnRoomLights && cell.Type != RoomType.Normal && !isHallway)
                AddLight(transform, center + Vector3.up * (wallHeight - 0.5f), RoomColor(cell.Type),
                         cellSize * 2.5f, roomLightIntensity, "RoomLight");
        }

        if (pillarFit != null) BuildPillars();
    }

    void BuildWall(MazeCell cell, int dir)
    {
        Vector3 cellCenter = CellToWorld(cell.Pos);
        Vector2Int v = Dir.Vec[dir];
        Vector3 edgeCenter = cellCenter + new Vector3(v.x, 0f, v.y) * (cellSize * 0.5f);
        bool alongX = dir == 0 || dir == 2; // N/S walls run along X
        Vector2Int neighborPos = cell.Pos + v;
        bool bordersHallway = cell.Type == RoomType.Hallway ||
                              (Data.InBounds(neighborPos) && Data.Get(neighborPos).Type == RoomType.Hallway);

        if (wallFit == null)
        {
            Vector3 scale = alongX
                ? new Vector3(cellSize + wallThickness, wallHeight, wallThickness)
                : new Vector3(wallThickness, wallHeight, cellSize + wallThickness);
            GameObject wall = Cube("Wall", edgeCenter + Vector3.up * (wallHeight * 0.5f), scale, wallMaterial);
            if (bordersHallway) Tint(wall, hallwayWallTint);
            SetObstacleLayer(wall);
            return;
        }

        // Without corner pillars, extend each wall by one thickness so the corners close up.
        float full = cellSize + (pillarFit == null ? wallThickness : 0f);
        int n = Mathf.Max(1, Mathf.RoundToInt(full / wallFit.Size.x));
        float stretch = full / (n * wallFit.Size.x);
        Vector3 along = alongX ? Vector3.right : Vector3.forward;

        for (int k = 0; k < n; k++)
        {
            float offset = ((k + 0.5f) / n - 0.5f) * full;
            GameObject wall = PlaceFitted(wallFit, "Wall", edgeCenter + along * offset, alongX ? 0f : 90f,
                                          new Vector3(stretch, 1f, 1f), true);
            if (bordersHallway) Tint(wall, hallwayWallTint);
        }
    }

    // A pillar goes on every grid corner where at least one wall touches.
    void BuildPillars()
    {
        for (int i = 0; i <= Data.Width; i++)
        {
            for (int j = 0; j <= Data.Height; j++)
            {
                bool up    = EdgeHasWall(new Vector2Int(i, j), 3);       // west edge of cell (i,j)
                bool down  = EdgeHasWall(new Vector2Int(i, j - 1), 3);   // west edge of cell (i,j-1)
                bool right = EdgeHasWall(new Vector2Int(i, j), 2);       // south edge of cell (i,j)
                bool left  = EdgeHasWall(new Vector2Int(i - 1, j), 2);   // south edge of cell (i-1,j)
                if (!(up || down || right || left)) continue;

                Vector3 pos = CellToWorld(new Vector2Int(i, j)) + new Vector3(-cellSize * 0.5f, 0f, -cellSize * 0.5f);
                PlaceFitted(pillarFit, "Pillar", pos, 0f, Vector3.one, true);
            }
        }
    }

    void SetObstacleLayer(GameObject go)
    {
        if (obstaclesLayer < 0) return;
        SetLayerRecursively(go.transform, obstaclesLayer);
    }

    static void SetLayerRecursively(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        for (int i = 0; i < root.childCount; i++)
            SetLayerRecursively(root.GetChild(i), layer);
    }

    // True if the edge on side 'dir' of 'cell' has a wall, checking both cells that share it.
    bool EdgeHasWall(Vector2Int cell, int dir)
    {
        Vector2Int other = cell + Dir.Vec[dir];
        return (Data.InBounds(cell) && Data.HasWall(cell, dir)) ||
               (Data.InBounds(other) && Data.HasWall(other, Dir.Opposite(dir)));
    }

    // ===== Spawn points

    void SpawnPlayer()
    {
        if (playerToSpawn == null)
        {
            PlayerController player = FindFirstObjectByType<PlayerController>();
            if (player != null)
                playerToSpawn = player.transform;
        }

        if (playerToSpawn == null)
        {
            Debug.LogError("Maze cannot place the player because no PlayerController was found or assigned.", this);
            return;
        }

        MazeSpawnPoint playerStart = GetFirst(SpawnType.PlayerStart);
        if (playerStart == null)
        {
            Debug.LogError("Maze has no PlayerStart spawn point.", this);
            return;
        }

        CharacterController controller = playerToSpawn.GetComponent<CharacterController>();
        bool wasControllerEnabled = controller != null && controller.enabled;
        if (controller != null)
            controller.enabled = false;

        playerToSpawn.SetPositionAndRotation(playerStart.transform.position, playerStart.transform.rotation);

        if (controller != null)
            controller.enabled = wasControllerEnabled;
    }

    void CreateSpawnPoints(List<SpawnPointInfo> infos)
    {
        pointsByType.Clear();
        var root = new GameObject("SpawnPoints").transform;
        root.SetParent(transform, false);
        var groups = new Dictionary<SpawnType, Transform>();

        foreach (var info in infos)
        {
            Transform group;
            if (!groups.TryGetValue(info.Type, out group))
            {
                group = new GameObject(info.Type.ToString()).transform;
                group.SetParent(root, false);
                groups[info.Type] = group;
                pointsByType[info.Type] = new List<MazeSpawnPoint>();
            }

            Vector3 center = CellToWorld(info.Cell);
            Vector3 pos = center;
            Quaternion rot = Quaternion.identity;

            if (info.Type == SpawnType.PlayerStart)
            {
                pos += Vector3.up * playerSpawnHeight;
                for (int d = 0; d < 4; d++)
                {
                    if (Data.HasWall(info.Cell, d)) continue;
                    Vector2Int v = Dir.Vec[d];
                    rot = Quaternion.LookRotation(new Vector3(v.x, 0f, v.y)); // face the first open corridor
                    break;
                }
            }
            else if (info.Type == SpawnType.RoomMob)
            {
                // WallDir carries the corner index 0-3
                int[] cx = {-1, -1, 1, 1};
                int[] cz = {-1, 1, -1, 1};
                int k = Mathf.Clamp(info.WallDir, 0, 3);
                Vector3 offset = new Vector3(cx[k], 0f, cz[k]) * (cellSize * 0.28f);
                pos = center + offset;
                rot = Quaternion.LookRotation(-offset);
            }
            else if (info.Type == SpawnType.Torch)
            {
                Vector2Int v = Dir.Vec[info.WallDir];
                Vector3 outward = new Vector3(v.x, 0f, v.y);
                pos = center + outward * (cellSize * 0.5f - wallThickness * 0.5f - 0.05f) + Vector3.up * torchHeight;
                rot = Quaternion.LookRotation(-outward) * Quaternion.Euler(0f, torchYawOffset, 0f);
            }

            var go = new GameObject($"{info.Type}_{info.Cell.x}_{info.Cell.y}");
            go.transform.SetParent(group);
            go.transform.SetPositionAndRotation(pos, rot);

            var sp = go.AddComponent<MazeSpawnPoint>();
            sp.type = info.Type;
            sp.cell = info.Cell;
            sp.room = Data.Get(info.Cell).Type;
            pointsByType[info.Type].Add(sp);

            if (info.Type == SpawnType.Torch) DecorateTorch(go.transform);
        }
    }

    void DecorateTorch(Transform point)
    {
        if (torchPrefab != null)
        {
            var torch = Instantiate(torchPrefab, point);
            torch.transform.localPosition = Vector3.zero;
            torch.transform.localRotation = Quaternion.identity;
        }
        if (addTorchLight)
        {
            // Slightly in front of the wall and above the flame
            Vector3 lightPos = point.position + point.forward * 0.4f + Vector3.up * 0.2f;
            AddLight(point, lightPos, torchLightColor, torchLightRange, torchLightIntensity, "TorchLight");
        }
    }

    int CountPoints()
    {
        int n = 0;
        foreach (var kv in pointsByType) n += kv.Value.Count;
        return n;
    }

    // ===== Room Dressing

    void DressRooms(int seed)
    {
        if (roomDressings == null || roomDressings.Count == 0) {
            Debug.Log("Room dressing: the Room Dressings list on MazeBuilder is empty, so no props were placed.");
            return;
            }
        var rng = new System.Random(seed ^ 0xD3E55); // own random stream: never changes the maze layout
        var root = new GameObject("RoomProps").transform;
        root.SetParent(transform, false);

        foreach (var d in roomDressings)
        {
            var names = new List<string>();
            if (d.props != null)
                foreach (var pr in d.props) names.Add(pr.prefab != null ? pr.prefab.name : "NULL PREFAB");
            Debug.Log($"Dressing entry '{d.type}': {names.Count} prop(s) [{string.Join(", ", names)}]");
        }

        var placed = new Dictionary<RoomType, int>();
        var roomCount = new Dictionary<RoomType, int>();

        foreach (var cell in Data.AllCells())
        {
            if (cell.Type == RoomType.Normal) continue;

            int rooms;
            roomCount.TryGetValue(cell.Type, out rooms); 
            roomCount[cell.Type] = rooms + 1;

            foreach (var dressing in roomDressings)
            {
                if (dressing.type != cell.Type || dressing.props == null) continue;
                foreach (var prop in dressing.props) {
                    if (prop.prefab == null) continue;
                    int n = PlaceProp(prop, cell, root, rng);
                    int have; 
                    placed.TryGetValue(cell.Type, out have); 
                    placed[cell.Type] = have + n;
                }
            }
        }

        var sb = new System.Text.StringBuilder("Room dressing: ");
        foreach (var kv in roomCount)
        {
            int n;
            placed.TryGetValue(kv.Key, out n);
            sb.Append($"{kv.Key} rooms {kv.Value} -> {n} props placed.");
        }
        Debug.Log(sb.ToString());

        foreach (var d in roomDressings)
        {
            if (d.props == null || d.props.Count == 0)
            {
                Debug.LogWarning($"Room dressing for {d.type} has no props in its list.");
            } else
            {
                foreach (var pr in d.props)
                {
                    if (pr.prefab == null) Debug.LogWarning($"A {d.type} dressing entry has no prefab assigned.");
                }
            }
        }        
    }

    // ===== Room Profiles

    public RoomProfile GetProfile(RoomType type)
    {
        if (roomProfiles == null) return null;
        foreach (var p in roomProfiles)
            if (p != null && p.roomType == type) return p;
        return null;
    }

    // A profile's props win; otherwise fall back to the old Room Dressings list.
    List<DressingProp> PropsFor(RoomType type)
    {
        var profile = GetProfile(type);
        if (profile != null && profile.props != null && profile.props.Count > 0) return profile.props;

        var list = new List<DressingProp>();
        if (roomDressings != null)
            foreach (var d in roomDressings)
                if (d.type == type && d.props != null) list.AddRange(d.props);
        return list;
    }

    Dictionary<RoomType, int> GuardCounts()
    {
        var counts = new Dictionary<RoomType, int>();
        if (roomProfiles == null) return counts;
        foreach (var p in roomProfiles)
            if (p != null && p.mobs != null && p.guardsPerRoom > 0) counts[p.roomType] = p.guardsPerRoom;
        return counts;
    }

    static KeyValuePair<Vector3, Quaternion> Spot(Vector3 p, Quaternion r) =>
        new KeyValuePair<Vector3, Quaternion>(p, r);

    int PlaceProp(DressingProp prop, MazeCell cell, Transform parent, System.Random rng)
    {
        int count = Mathf.Max(1, prop.count);
        float scale = prop.scale > 0.01f ? prop.scale : 1f;

        Vector3 center = CellToWorld(cell.Pos);
        float half = cellSize * 0.5f;
        var spots = new List<KeyValuePair<Vector3, Quaternion>>();

        switch (prop.anchor)
        {
            case PropAnchor.Center:
                spots.Add(Spot(center, Quaternion.identity));
                break;

            case PropAnchor.Corners:
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 offset = new Vector3(sx, 0f, sz) * (half - prop.inset);
                        if (offset.sqrMagnitude < 0.0001f) continue;
                        spots.Add(Spot(center + offset, Quaternion.LookRotation(-offset)));
                    }
                break;

            case PropAnchor.AgainstWalls:
                for (int d = 0; d < 4; d++)
                {
                    if (!Data.HasWall(cell.Pos, d)) continue; // never block a doorway
                    Vector2Int v = Dir.Vec[d];
                    Vector3 outward = new Vector3(v.x, 0f, v.y);
                    spots.Add(Spot(center + outward * (half - wallThickness * 0.5f - prop.inset),
                                   Quaternion.LookRotation(-outward)));
                }
                break;

            case PropAnchor.Scatter:
                for (int i = 0; i < prop.count; i++)
                {
                    float rx = ((float)rng.NextDouble() * 2f - 1f) * (half - prop.inset);
                    float rz = ((float)rng.NextDouble() * 2f - 1f) * (half - prop.inset);
                    spots.Add(Spot(center + new Vector3(rx, 0f, rz), Quaternion.Euler(0f, rng.Next(360), 0f)));
                }
                break;
        }

        if (prop.anchor != PropAnchor.Scatter) Shuffle(spots, rng);
        int n = (prop.anchor == PropAnchor.Scatter || prop.anchor == PropAnchor.Center)
            ? spots.Count : Mathf.Min(prop.count, spots.Count);

        Fitted fit = GetFit(prop.prefab);
        for (int i = 0; i < n; i++)
        {
            Quaternion rot = spots[i].Value * Quaternion.Euler(0f, prop.yawOffset, 0f);
            GameObject go = fit != null
                ? PlaceFitted(fit, prop.prefab.name, spots[i].Key, rot.eulerAngles.y, Vector3.one * prop.scale)
                : Instantiate(prop.prefab, spots[i].Key, rot);
            go.transform.SetParent(parent); // keeps world position
        }
        return n;
    }

    // Auto-centered, sitting on the floor, collider added if missing (same fitting as walls).
    Fitted GetFit(GameObject prefab)
    {
        Fitted f;
        if (!fitCache.TryGetValue(prefab, out f))
        {
            f = Measure(prefab, false);
            fitCache[prefab] = f;
        }
        return f;
    }

    static void Shuffle<T>(List<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            T tmp = list[i]; list[i] = list[j]; list[j] = tmp;
        }
    }

    // ===== End node (exit)
    void CreateExit()
    {
        Exit = null;
        Vector2Int endCell = Data.EndCell;
        Vector3 center = CellToWorld(endCell);

        // Face the shortest route from the start, and place a wall-mounted door opposite that approach.
        Vector3 approachDirection = Vector3.zero;
        int approachDir = -1;
        List<Vector2Int> path = Data.FindPath(Data.Start, endCell);
        if (path.Count > 1)
        {
            Vector2Int approachStep = path[path.Count - 2] - endCell;
            approachDirection = new Vector3(approachStep.x, 0f, approachStep.y);
            for (int d = 0; d < 4; d++)
            {
                if (Dir.Vec[d] == approachStep)
                {
                    approachDir = d;
                    break;
                }
            }
        }

        int wallDir = -1;
        if (approachDir >= 0 && Data.HasWall(endCell, Dir.Opposite(approachDir)))
            wallDir = Dir.Opposite(approachDir);
        for (int d = 0; d < 4 && wallDir < 0; d++)
            if (Data.HasWall(endCell, d))
                wallDir = d;

        bool atCenter = exitAtCenter || wallDir < 0;

        Vector3 outward = wallDir >= 0 ? new Vector3(Dir.Vec[wallDir].x, 0f, Dir.Vec[wallDir].y) : Vector3.back;
        Vector3 pos = atCenter ? center : center + outward * (cellSize * 0.5f - wallThickness * 0.5f - 0.15f);
        Quaternion facing = atCenter && approachDirection.sqrMagnitude > 0f
            ? Quaternion.LookRotation(approachDirection)
            : wallDir >= 0 ? Quaternion.LookRotation(-outward) : Quaternion.identity;

        var root = new GameObject("Exit").transform;
        root.SetParent(transform, false);

        if (exitPrefab != null)
        {
            Fitted fit = GetFit(exitPrefab);
            float yaw = facing.eulerAngles.y + exitYawOffset;
            GameObject go = fit != null ? PlaceFitted(fit, exitPrefab.name, pos, yaw, Vector3.one) : Instantiate(exitPrefab, pos, Quaternion.Euler(0f, yaw, 0f));
            ApplyExitGlow(go);
            go.transform.SetParent(root);
        }
        else
        {
            BuildPlaceholderDoorway(root, pos, facing);
        }

        Vector3 spotlightPosition = pos + Vector3.up * (wallHeight - 0.15f);
        Vector3 spotlightTarget = pos + facing * Vector3.forward * Mathf.Min(cellSize * 0.25f, 1.25f) + Vector3.up * 0.04f;
        Light spotlight = AddSpotlight(root, spotlightPosition, spotlightTarget,
                                       exitSpotlightColor,
                                       cellSize * exitSpotlightRangeMultiplier,
                                       exitSpotlightIntensity, exitSpotlightAngle, "ExitSpotlight");
        CreateExitSpotlightLens(root, spotlightPosition);
        CreateExitSpotlightBeam(root, spotlightPosition, spotlightTarget);
        Debug.Log($"Exit spotlight spawned (intensity {spotlight.intensity:F1}, range {spotlight.range:F1}).", spotlight);

        // Trigger: just in front of the doorway (or around the rope), not the whole room
        var trig = new GameObject("ExitTrigger");
        trig.transform.SetParent(root, false);
        var box = trig.AddComponent<BoxCollider>();
        box.isTrigger = true;
        if (atCenter)
        {
            trig.transform.position = center;
            box.center = new Vector3(0f, wallHeight * 0.5f, 0f);
            box.size = new Vector3(2.4f, wallHeight, 2.4f);
        }
        else
        {
            trig.transform.SetPositionAndRotation(pos - outward * 0.7f, facing);
            box.center = new Vector3(0f, wallHeight * 0.5f, 0f);
            box.size = new Vector3(cellSize * 0.45f, wallHeight, 1.6f);
        }
        Exit = trig.AddComponent<MazeExit>();
        Exit.PlayerReached += ReturnToExitScene;
    }

    /// A glowing golden doorway made of cubes, so the End node reads as "the exit" before any art exists.
    void BuildPlaceholderDoorway(Transform parent, Vector3 pos, Quaternion rot)
    {
        float w = cellSize * 0.45f, h = Mathf.Min(wallHeight * 0.85f, 2.8f), t = 0.25f;

        Material template = floorMaterial != null ? floorMaterial : wallMaterial;
        if (template == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            template = tmp.GetComponent<Renderer>().sharedMaterial;
            DestroyImmediate(tmp);
        }
        Material frameMat = FlatMaterial(template, exitColor * 0.6f, exitColor * (exitGlow * 0.4f));
        Material portalMat = FlatMaterial(template, exitColor, exitColor * exitGlow);

        var door = new GameObject("Doorway").transform;
        door.SetParent(parent, false);
        door.SetPositionAndRotation(pos, rot);

        Part(door, "PostLeft",  new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(t, h, t), frameMat);
        Part(door, "PostRight", new Vector3(w * 0.5f, h * 0.5f, 0f),  new Vector3(t, h, t), frameMat);
        Part(door, "Lintel",    new Vector3(0f, h + t * 0.5f, 0f),    new Vector3(w + t * 2f, t, t), frameMat);
        RemoveCollider(Part(door, "Glow", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, 0.05f), portalMat));
    }

    static GameObject Part(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }
    
    // ===== Hallways

    // A special room gets markers, a colored light, dressing and torches. Hallways are plain and dark

    static bool IsSpecial(MazeCell c)
    {
        return c.Type != RoomType.Normal && c.Type != RoomType.Hallway;
    }

    void CreateHallways()
    {
        hallways.Clear();
        if (Data.Hallways.Count == 0) return;

        var root = new GameObject("Hallways").transform;
        root.SetParent(transform, false);

        List<MazeSpawnPoint> endPoints;
        if (!pointsByType.TryGetValue(SpawnType.HallwayEnd, out endPoints))
        {
            endPoints = new List<MazeSpawnPoint>();
            pointsByType[SpawnType.HallwayEnd] = endPoints;
        }

        var lengths = new List<int>();
        for (int i = 0; i < Data.Hallways.Count; i++)
        {
            HallwayInfo info = Data.Hallways[i];
            Vector2Int step = Dir.Vec[info.Dir];
            Vector3 along = new Vector3(step.x, 0f, step.y);
            Vector3 a = CellToWorld(info.Cells[0]);
            Vector3 b = CellToWorld(info.Cells[info.Cells.Count - 1]);
            float lengthMeters = info.Cells.Count * cellSize;

            var go = new GameObject($"Hallway_{i}");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(along));

            // Trigger covering the whole hallway (local Z runs along it)
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(cellSize, wallHeight, lengthMeters);
            box.center = new Vector3(0f, wallHeight * 0.5f, 0f);

            // End points face down the hallway toward the other end
            var endA = MakeEnd($"Hallway_{i}_EndA", a, along, go.transform, info.Cells[0]);
            var endB = MakeEnd($"Hallway_{i}_EndB", b, -along, go.transform, info.Cells[info.Cells.Count - 1]);
            endPoints.Add(endA);
            endPoints.Add(endB);

            var hall = go.AddComponent<MazeHallway>();
            hall.Init(i, info.Cells.Count, lengthMeters, endA, endB);
            hallways.Add(hall);
            lengths.Add(info.Cells.Count);
        }
        Debug.Log($"Hallways: {hallways.Count} (lengths in cells: {string.Join(", ", lengths)})");
    }

    MazeSpawnPoint MakeEnd(string name, Vector3 pos, Vector3 facing, Transform parent, Vector2Int cell)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(facing));

        var trigger = go.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(cellSize, wallHeight, cellSize);
        trigger.center = new Vector3(0f, wallHeight * 0.5f, 0f);
        go.AddComponent<HallwayTrigger>();

        var sp = go.AddComponent<MazeSpawnPoint>();
        sp.type = SpawnType.HallwayEnd;
        sp.cell = cell;
        sp.room = RoomType.Hallway;
        return sp;
    }

    // ===== Special Room Markers

    // A glowing square frame on the floor, which emits light with a darker square on top to leave a glowing border. Boss rooms have a larger one
    void BuildRoomMarker(Vector3 center, RoomType type, GameObject floor)
    {
        Color c = RoomColor(type);
        float size = cellSize * (type == RoomType.End ? 0.85f : 0.6f);
        Material template = floorMaterial != null ? floorMaterial : floor.GetComponent<Renderer>().sharedMaterial;

        var frame = Cube("RoomMarker", center + Vector3.up * 0.015f, new Vector3(size, 0.03f, size), null);
        frame.GetComponent<Renderer>().sharedMaterial = FlatMaterial(template, c, c * markerGlow);

        var inner = Cube("RoomMarkerInner", center + Vector3.up * 0.02f, new Vector3(size * 0.82f, 0.04f, size * 0.82f), null);
        inner.GetComponent<Renderer>().sharedMaterial =
            FlatMaterial(template, Color.Lerp(Color.black, c, 0.12f), Color.black);

        RemoveCollider(frame);
        RemoveCollider(inner);
    }

    static Material FlatMaterial(Material template, Color albedo, Color emission)
    {
        var m = new Material(template);
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", albedo);
        if (m.HasProperty("_Color")) m.SetColor("_Color", albedo);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
        if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 0f);
        if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

        if (emission.maxColorComponent > 0.001f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
        }
        return m;
    }

    static void RemoveCollider(GameObject go)
    {
        var col = go.GetComponent<Collider>();
        if (col == null) return;
        if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
    }

    void OnDrawGizmos()
    {
        if (!drawRoomGizmos || Data == null) return;
        foreach (var cell in Data.AllCells())
        {
            if (cell.Type == RoomType.Normal) continue;
            Gizmos.color = cell.Type == RoomType.Hallway ? new Color(0.65f, 0.65f, 0.65f) : RoomColor(cell.Type);
            Gizmos.DrawWireCube(CellToWorld(cell.Pos) + Vector3.up * (wallHeight * 0.5f), new Vector3(cellSize, wallHeight, cellSize));
        }
    }


    // ===== Helpers

    GameObject Cube(string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(transform);
        go.transform.position = pos;
        go.transform.localScale = scale;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    void DecorateFloor(Vector3 cellCenter, System.Random rng)
    {
        if (rng.NextDouble() > debrisSpawnChance) return;

        GameObject prefab = floorDebrisPrefabs[rng.Next(floorDebrisPrefabs.Length)];
        if (prefab == null) return;

        // Make sure to keep the debris away from the exact walls so it doesn't clip into the bricks
        float margin = cellSize * 0.4f;
        float offsetX = (float)(rng.NextDouble() * 2.0 - 1.0) * margin;
        float offsetZ = (float)(rng.NextDouble() * 2.0 - 1.0) * margin;

        Vector3 pos = cellCenter + new Vector3(offsetX, 0f, offsetZ);
        Quaternion rot = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);

        var debris = Instantiate(prefab, pos, rot, transform);
        debris.name = "FloorDebris";
    }

    static void AddLight(Transform parent, Vector3 worldPos, Color color, float range, float intensity, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = worldPos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None; // shadows on many point lights get expensive fast
    }

    static Light AddSpotlight(Transform parent, Vector3 worldPos, Vector3 target, Color color, float range,
                              float intensity, float angle, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.SetPositionAndRotation(worldPos, Quaternion.LookRotation(target - worldPos));
        var light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.spotAngle = angle;
        light.shadows = LightShadows.None;
        return light;
    }

    void CreateExitSpotlightLens(Transform parent, Vector3 worldPos)
    {
        GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        lens.name = "ExitSpotlightLens";
        lens.transform.SetParent(parent);
        lens.transform.SetPositionAndRotation(worldPos, Quaternion.identity);
        lens.transform.localScale = Vector3.one * 0.28f;

        Renderer renderer = lens.GetComponent<Renderer>();
        if (exitSpotlightLensMaterial == null)
        {
            Material template = floorMaterial != null ? floorMaterial : wallMaterial;
            if (template == null) template = renderer.sharedMaterial;

            Color lensColor = Color.Lerp(exitSpotlightColor, Color.white, 0.25f);
            exitSpotlightLensMaterial = FlatMaterial(template, lensColor, lensColor * (exitGlow + 2f));
        }
        renderer.sharedMaterial = exitSpotlightLensMaterial;
        RemoveCollider(lens);
    }

    void ApplyExitGlow(GameObject exitObject)
    {
        foreach (Renderer renderer in exitObject.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                Material source = materials[i];
                if (source == null || !source.HasProperty("_EmissionColor")) continue;

                Material glowingMaterial = new Material(source);
                glowingMaterial.name = source.name + " (Exit Glow)";
                glowingMaterial.EnableKeyword("_EMISSION");
                glowingMaterial.SetColor("_EmissionColor", exitColor * exitGlow);
                materials[i] = glowingMaterial;
                exitGlowMaterials.Add(glowingMaterial);
                changed = true;
            }

            if (changed)
                renderer.sharedMaterials = materials;
        }
    }

    void CreateExitSpotlightBeam(Transform parent, Vector3 worldPos, Vector3 target)
    {
        Vector3 direction = target - worldPos;
        float length = direction.magnitude;
        if (length <= 0.01f) return;

        GameObject beam = new GameObject("ExitSpotlightBeam");
        beam.transform.SetParent(parent, false);
        beam.transform.SetPositionAndRotation(worldPos, Quaternion.FromToRotation(Vector3.up, direction));

        const int segments = 32;
        float radius = length * Mathf.Tan(exitSpotlightAngle * 0.5f * Mathf.Deg2Rad);
        var vertices = new Vector3[segments + 2];
        vertices[0] = Vector3.zero;
        vertices[segments + 1] = new Vector3(0f, length, 0f);
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius, length, Mathf.Sin(angle) * radius);
        }

        var triangles = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            int current = i + 1;
            int next = (i + 1) % segments + 1;
            int side = i * 3;
            triangles[side] = 0;
            triangles[side + 1] = current;
            triangles[side + 2] = next;
            int baseIndex = segments * 3 + side;
            triangles[baseIndex] = segments + 1;
            triangles[baseIndex + 1] = next;
            triangles[baseIndex + 2] = current;
        }

        exitSpotlightBeamMesh = new Mesh { name = "ExitSpotlightBeamMesh" };
        exitSpotlightBeamMesh.vertices = vertices;
        exitSpotlightBeamMesh.triangles = triangles;
        exitSpotlightBeamMesh.RecalculateNormals();
        beam.AddComponent<MeshFilter>().sharedMesh = exitSpotlightBeamMesh;
        var renderer = beam.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = GetExitSpotlightBeamMaterial();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    Material GetExitSpotlightBeamMaterial()
    {
        if (exitSpotlightBeamMaterial != null) return exitSpotlightBeamMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        exitSpotlightBeamMaterial = new Material(shader);
        Color beamColor = exitSpotlightColor;
        beamColor.a = 0.2f;
        if (exitSpotlightBeamMaterial.HasProperty("_BaseColor"))
            exitSpotlightBeamMaterial.SetColor("_BaseColor", beamColor);
        if (exitSpotlightBeamMaterial.HasProperty("_Color"))
            exitSpotlightBeamMaterial.SetColor("_Color", beamColor);
        if (exitSpotlightBeamMaterial.HasProperty("_Surface"))
            exitSpotlightBeamMaterial.SetFloat("_Surface", 1f);
        if (exitSpotlightBeamMaterial.HasProperty("_Blend"))
            exitSpotlightBeamMaterial.SetFloat("_Blend", 2f);
        if (exitSpotlightBeamMaterial.HasProperty("_SrcBlend"))
            exitSpotlightBeamMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (exitSpotlightBeamMaterial.HasProperty("_DstBlend"))
            exitSpotlightBeamMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        if (exitSpotlightBeamMaterial.HasProperty("_ZWrite"))
            exitSpotlightBeamMaterial.SetFloat("_ZWrite", 0f);
        if (exitSpotlightBeamMaterial.HasProperty("_Cull"))
            exitSpotlightBeamMaterial.SetFloat("_Cull", 0f);
        exitSpotlightBeamMaterial.SetOverrideTag("RenderType", "Transparent");
        exitSpotlightBeamMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        exitSpotlightBeamMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return exitSpotlightBeamMaterial;
    }

    static void Tint(GameObject go, Color c)
    {
        if (c == Color.clear) return;
        var r = go.GetComponentInChildren<Renderer>();
        if (r != null) r.material.color = c; // per-object material instance
    }

    static Color RoomColor(RoomType t)
    {
        switch (t)
        {
            case RoomType.Start:    return new Color(0.3f, 0.8f, 0.3f);
            case RoomType.Treasure: return new Color(1f, 0.8f, 0.2f);
            case RoomType.Shop:     return new Color(0.3f, 0.7f, 1f);
            case RoomType.End:      return new Color(0.9f, 0.15f, 0.15f);
            default:                return Color.clear;
        }
    }

    [ContextMenu("Clear")]
    public void Clear()
    {
        IsBuilt = false;
        pointsByType.Clear();
        if (exitSpotlightLensMaterial != null)
        {
            if (Application.isPlaying) Destroy(exitSpotlightLensMaterial); else DestroyImmediate(exitSpotlightLensMaterial);
            exitSpotlightLensMaterial = null;
        }
        if (exitSpotlightBeamMaterial != null)
        {
            if (Application.isPlaying) Destroy(exitSpotlightBeamMaterial); else DestroyImmediate(exitSpotlightBeamMaterial);
            exitSpotlightBeamMaterial = null;
        }
        if (exitSpotlightBeamMesh != null)
        {
            if (Application.isPlaying) Destroy(exitSpotlightBeamMesh); else DestroyImmediate(exitSpotlightBeamMesh);
            exitSpotlightBeamMesh = null;
        }
        foreach (Material material in exitGlowMaterials)
        {
            if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
        }
        exitGlowMaterials.Clear();
        if (ceilingMaterial != null)
        {
            if (Application.isPlaying) Destroy(ceilingMaterial); else DestroyImmediate(ceilingMaterial);
            ceilingMaterial = null;
        }
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
        }
    }
}