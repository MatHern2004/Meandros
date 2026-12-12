using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Drop-in hallway enemy spawner (Spencer can use itfor the minotaur mob).
// When the player walks into a hallway, one mob from the hallwayy room profile's mob table spawns at the far end,
// facing down the hallway. Mob choice is weighted and can repeat per seed
public class HallwayChaseSpawner : MonoBehaviour
{
    [SerializeField] MazeBuilder maze;
    [SerializeField] Transform playerTarget;
    [Tooltip("Used when the Hallway room profile has no mob table.")]
    [SerializeField] MobTable fallbackMobs;
    [Tooltip("Spawn again each time the player re-enters. Off = one mob per hallway.")]
    [SerializeField] bool respawnOnReenter = false;
    [Tooltip("Seconds to wait after the player steps in before the mob appears.")]
    [SerializeField] float spawnDelay = 0f;

    readonly Dictionary<int, GameObject> active = new Dictionary<int, GameObject>();
    readonly HashSet<int> done = new HashSet<int>();
    readonly List<MazeHallway> hooked = new List<MazeHallway>();
    System.Random rng;

    void OnEnable()
    {
        if (maze == null) return;
        maze.MazeBuilt += Hook;
        if (maze.IsBuilt) Hook(maze);
    }

    void OnDisable()
    {
        if (maze != null) maze.MazeBuilt -= Hook;
        Unhook();
    }

    void Hook(MazeBuilder m)
    {
        Unhook();
        foreach (var g in active.Values) if (g != null) Destroy(g);
        active.Clear();
        done.Clear();
        rng = new System.Random(m.CurrentSeed ^ 0xC4A5E);

        foreach (var h in m.Hallways)
        {
            h.PlayerEntered += OnEntered;
            hooked.Add(h);
        }
    }

    void Unhook()
    {
        foreach (var h in hooked) if (h != null) h.PlayerEntered -= OnEntered;
        hooked.Clear();
    }

    void OnEntered(MazeHallway hall, MazeSpawnPoint entry, MazeSpawnPoint far)
    {
        if (!respawnOnReenter && !done.Add(hall.Id)) return;

        RoomProfile profile = maze.GetProfile(RoomType.Hallway);
        MobTable table = profile != null && profile.mobs != null ? profile.mobs : fallbackMobs;
        GameObject prefab = table != null ? table.Roll(rng) : null;
        if (prefab == null) return;

        StartCoroutine(SpawnAfterDelay(hall.Id, prefab, far.transform.position, far.transform.rotation));
    }

    IEnumerator SpawnAfterDelay(int id, GameObject prefab, Vector3 pos, Quaternion rot)
    {
        if (spawnDelay > 0f) yield return new WaitForSeconds(spawnDelay);

        GameObject old;
        if (active.TryGetValue(id, out old) && old != null) Destroy(old);
        GameObject mob = Instantiate(prefab, pos, rot);
        active[id] = mob;

        if (playerTarget == null)
        {
            PlayerHealth player = FindAnyObjectByType<PlayerHealth>();
            if (player != null) playerTarget = player.transform;
        }

        MobTargeting.AssignPlayerTarget(mob, playerTarget);
    }
}