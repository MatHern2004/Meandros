using UnityEngine;
using System.Collections.Generic;
using System.Linq;

///  Pipeline for the generation:
/// 1. Reserve straight hallways (3-5 cells) before carving anything
/// 2a. Carve out a perfect maze, using a recursive backtracker with long, winding corridors
/// 2b. Plus the hallways into the maze at both ends. Since the maze already connects both outside cells, the hallway becomes a loop, so it is never the only way anywhere
/// 3. Braid it by removing some dead ends to create loops, never into a hallway
/// 4. Calculate BFS distances from the start
/// 5. Place the special rooms, including the boss, shop, and treasure rooms, using distance and dead end rules

public static class MazeGenerator
{
    public static MazeData Generate(MazeSettings s, int seed)
    {
        var rng = new System.Random(seed);
        var maze = new MazeData(s.width, s.height);  
        maze.Start = new Vector2Int(0, 0);

        ReserveHallways(maze, s, seed);
        CarvePassages(maze, rng, maze.Start);
        ConnectHallways(maze);
        Braid(maze, rng, s.braidChance);

        maze.ComputeDistances(maze.Start);
        PlaceSpecialRooms(maze, rng, s);

        if (!maze.AllReachableWithoutHallways())
        {
            Debug.LogError("Maze generation failed: not all cells are reachable without going through hallways. This should never happen.");
        }
        return maze;
    }

    // First Step
    static void ReserveHallways(MazeData maze, MazeSettings s, int seed)
    {
        if (s.hallwayCountMax <= 0) return;

        var rng = new System.Random(seed ^ 0x4A11);
        int target = rng.Next(s.hallwayCountMin, s.hallwayLengthMax + 1);
        var footprint = new HashSet<Vector2Int>();
        var hallwayCells = new HashSet<Vector2Int>();

        for (int attempt = 0; attempt < 300 && maze.Hallways.Count < target; attempt++)
        {
            int length = rng.Next(s.hallwayLengthMin, s.hallwayLengthMax + 1);
            int dir = rng.Next(4);
            Vector2Int step = Dir.Vec[dir];
            Vector2Int first = new Vector2Int(rng.Next(maze.Width), rng.Next(maze.Height));

            var cells = new List<Vector2Int>();
            for (int i = 0; i < length; i++) cells.Add(first + step * i);
            Vector2Int outerA = first - step;
            Vector2Int outerB = first + step * length;

            if (!IsValidHallway(maze, s, cells, outerA, outerB, footprint, hallwayCells)) continue;

            // Tentatively reserve, then make sure the rest of the grid is still one connected piece
            foreach (var c in cells) { var mc = maze.Get(c); mc.Type = RoomType.Hallway; mc.Visited = true; }
            if (!NonHallwayConnected(maze))
            {
                foreach (var c in cells) { var mc = maze.Get(c); mc.Type = RoomType.Normal; mc.Visited = false; }
                continue;
            }

            // Accept: open the walls between the hallway's own cells (side walls stay closed)
            for (int i = 0; i < length - 1; i++) maze.RemoveWall(cells[i], dir);
            foreach (var c in cells) { footprint.Add(c); hallwayCells.Add(c); }
            footprint.Add(outerA);
            footprint.Add(outerB);

            maze.Hallways.Add(new HallwayInfo { Cells = cells, Dir = dir, OuterA = outerA, OuterB = outerB });
        }

        if (maze.Hallways.Count < s.hallwayCountMin) {
            Debug.LogWarning($"Maze: only placed {maze.Hallways.Count} of {s.hallwayCountMin} requested hallways " + "(maze too small, or hallways too long or too far from the start)."); 
            }
    }

    static bool IsValidHallway(MazeData maze, MazeSettings s, List<Vector2Int> cells, Vector2Int outerA, Vector2Int outerB, HashSet<Vector2Int> footprint, HashSet<Vector2Int> hallwayCells)
    {
        var all = new List<Vector2Int>(cells) { outerA, outerB };
        foreach (var c in all)
        {
            if (!maze.InBounds(c)) return false; // needs the room at both ends
            if (footprint.Contains(c)) return false; // no overlap with other hallways
            if (Mathf.Abs(c.x - maze.Start.x) + Mathf.Abs(c.y - maze.Start.y) < s.hallwayMinDistanceFromStart)
                return false; // keeps away from the player spawn
        }
        if (cells.Contains(maze.Start)) return false;

        foreach (var c in cells) // hallways shouldn't touch each other
            for (int d = 0; d < 4; d++)
                if (hallwayCells.Contains(c + Dir.Vec[d])) return false;
        return true;
    }

    static bool NonHallwayConnected(MazeData maze)
    {
        int total = 0;
        foreach (var c in maze.AllCells()) if (!c.IsHallway) total++;

        var seen = new HashSet<Vector2Int> {maze.Start};
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(maze.Start);
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                Vector2Int n = cur + Dir.Vec[d];
                if (!maze.InBounds(n) || maze.Get(n).IsHallway || !seen.Add(n)) continue;
                queue.Enqueue(n);
            }
        }
        return seen.Count == total;
    }

    static void ConnectHallways(MazeData maze)
    {
        foreach (var h in maze.Hallways)
        {
            maze.RemoveWall(h.OuterA, h.Dir); // outside cell A -> the first hallway cell
            maze.RemoveWall(h.Cells[h.Cells.Count - 1], h.Dir); // last hallway cell -> outside cell B
        }
    }

    // Second Step
    static void CarvePassages(MazeData maze, System.Random rng, Vector2Int start)
    {
        var stack = new Stack<MazeCell>();
        var first = maze.Get(start);
        do { first = maze.Cells[rng.Next(maze.Width), rng.Next(maze.Height)]; }
        while (first.IsHallway);

        first.Visited = true;
        stack.Push(first);
        int[] dirs = {0, 1, 2, 3};

        while (stack.Count > 0)
        {
            var current = stack.Peek();
            Shuffle(dirs, rng);
            bool carved = false;
            foreach (int d in dirs)
            {
                Vector2Int n = current.Pos + Dir.Vec[d];
                if (!maze.InBounds(n)) continue;
                var nextCell = maze.Get(n);
                if (nextCell.Visited) continue;

                // Carve out the passages
                maze.RemoveWall(current.Pos, d);
                nextCell.Visited = true;
                stack.Push(nextCell);
                carved = true;
                break;
            }
            if (!carved) stack.Pop();
        }
    }

    // Third Step
    static void Braid(MazeData maze, System.Random rng, float chance)
    {
        if (chance <= 0f) return;
        var deadEnds = maze.AllCells().Where(c => c.IsDeadEnd).ToList();
        foreach (var cell in deadEnds)
        {
            if (!cell.IsDeadEnd) continue; // this is a check if a neighbor's braid has already fixed it
            if (rng.NextDouble() > chance) continue;

            var options = new List<int>();
            var preferred = new List<int>();
            for (int d = 0; d < 4; d++)
            {
                if (!maze.HasWall(cell.Pos, d)) continue;
                Vector2Int n = cell.Pos + Dir.Vec[d];
                if (!maze.InBounds(n) || maze.Get(n).IsHallway) continue; // never open a hallways side wall
                options.Add(d);
                if (maze.Get(n).IsDeadEnd) preferred.Add(d);
            }
            if (options.Count == 0) continue;
            var pool = preferred.Count > 0 ? preferred : options;
            maze.RemoveWall(cell.Pos, pool[rng.Next(pool.Count)]);
        }
    }

    // Fifth step
    static void PlaceSpecialRooms(MazeData maze, System.Random rng, MazeSettings s)
    {
        var placed = new List<MazeCell>();

        var startCell = maze.Get(maze.Start);
        startCell.Type = RoomType.Start;
        placed.Add(startCell);

        // Never place a special room inside a hallway, and when there is room, not near one, so that the hallways stay dark
        var allowed = maze.AllCells().Where(c => c != startCell && !c.IsHallway).ToList();
        var others = allowed.Where(c => !maze.IsNearHallway(c.Pos, s.hallwayDarkBuffer)).ToList();
        if (others.Count < s.treasureRooms + 3) others = allowed;

        // End node (the exit): farthest dead end, falls back to farthest cell if braiding removed them all
        var boss = others.OrderBy(c => c.IsDeadEnd ? 0 : 1).ThenByDescending(c => c.DistanceFromStart).First();
        boss.Type = RoomType.End;
        maze.EndCell = boss.Pos;
        placed.Add(boss);


        // For the shop room, something middle distance, with dead ends being preferred
        if (s.hasShop)
        {
            var band = others.Where(
                c => c.Type == RoomType.Normal && c.DistanceFromStart >= maze.MaxDistance * 0.3f && c.DistanceFromStart <= maze.MaxDistance * 0.7f)
                .OrderBy(c => c.IsDeadEnd ? 0 : 1)
                .ThenBy(_ => rng.Next());

            var shop = TryPick(band, placed, s.minSpecialSpacing) ?? TryPick(band, placed, 1);
            if (shop != null) { 
                shop.Type = RoomType.Shop; 
                placed.Add(shop); }
        }

        // For the treasure room, it picks dead ends first, but shuffled so that they're spread around
        for (int i = 0; i < s.treasureRooms; i++)
        {
            var candidates = others.Where(c => c.Type == RoomType.Normal).OrderBy(c => c.IsDeadEnd ? 0 : 1).ThenBy(_ => rng.Next());
            var treasure = TryPick(candidates, placed, s.minSpecialSpacing) ?? TryPick(candidates, placed, 1);
            if (treasure == null) break;
            treasure.Type = RoomType.Treasure;
            placed.Add(treasure);
        }


    } 

    static MazeCell TryPick(IEnumerable<MazeCell> candidates, List<MazeCell> placed, int minSpacing)
    {
        foreach (var c in candidates)
        {
            if (c.Type != RoomType.Normal) continue;
            bool ok = true;
            foreach (var p in placed)
            {
                int manhattan = Mathf.Abs(c.Pos.x - p.Pos.x) + Mathf.Abs(c.Pos.y - p.Pos.y);
                if (manhattan < minSpacing) {
                    ok = false; 
                    break; 
                }
            }
            if (ok) return c;
        }
        return null;
    }

    static void Shuffle(int[] a, System.Random rng)
    {
        for (int i = a.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (a[i], a[j]) = (a[j], a[i]);
        }
    }
}
