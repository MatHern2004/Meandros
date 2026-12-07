using System;
using System.Collections.Generic;
using UnityEngine;

[Flags]
public enum Walls : byte { None = 0, North = 1, East = 2, South = 4, West = 8, All = 15 }

public enum RoomType { Normal, Start, Treasure, Shop, Boss, Hallway }

/// Direction helpers. Index order is always N, E, S, W.
/// Grid +Y maps to world +Z (north), grid +X maps to world +X (east).
public static class Dir
{
    public static readonly Vector2Int[] Vec =
    {
        new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0)
    };
    public static readonly Walls[] Flag = { Walls.North, Walls.East, Walls.South, Walls.West };
    public static int Opposite(int d) => (d + 2) % 4;
}

public class MazeCell
{
    public Vector2Int Pos;
    public Walls Walls = Walls.All;
    public RoomType Type = RoomType.Normal;
    public int DistanceFromStart = -1;
    public bool Visited; // used only during carving
    public bool IsHallway => Type == RoomType.Hallway;

    public int OpenCount
    {
        get
        {
            int open = 0;
            for (int i = 0; i < 4; i++) if ((Walls & Dir.Flag[i]) == 0) open++;
            return open;
        }
    }
    public bool IsDeadEnd => OpenCount == 1;
}

public class HallwayInfo
{
    public List<Vector2Int> Cells = new List<Vector2Int>(); // ordered from end A to end B
    public int Dir;                                         // direction index from A toward B
    public Vector2Int OuterA;                               // normal cell just outside end A
    public Vector2Int OuterB;                               // normal cell just outside end B
}

/// Pure data (no Unity objects), so it is easy to hand to A*, enemy spawners, UI minimap, etc.
public class MazeData
{
    public readonly int Width, Height;
    public readonly MazeCell[,] Cells;
    public Vector2Int Start;
    public Vector2Int BossCell;
    public int MaxDistance;
    public readonly List<HallwayInfo> Hallways = new List<HallwayInfo>();

    public MazeData(int width, int height)
    {
        Width = width; Height = height;
        Cells = new MazeCell[width, height];
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                Cells[x, y] = new MazeCell { Pos = new Vector2Int(x, y) };
    }

    public bool InBounds(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < Width && p.y < Height;
    public MazeCell Get(Vector2Int p) => Cells[p.x, p.y];

    public IEnumerable<MazeCell> AllCells()
    {
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                yield return Cells[x, y];
    }

    public bool HasWall(Vector2Int p, int dir) => (Get(p).Walls & Dir.Flag[dir]) != 0;

    /// Opens the wall between p and its neighbor in direction dir (both sides).
    public void RemoveWall(Vector2Int p, int dir)
    {
        Vector2Int n = p + Dir.Vec[dir];
        Get(p).Walls &= ~Dir.Flag[dir];
        Get(n).Walls &= ~Dir.Flag[Dir.Opposite(dir)];
    }

    /// Neighbors you can walk to directly (no wall in between). Use this as your A* graph.
    public IEnumerable<Vector2Int> OpenNeighbors(Vector2Int p)
    {
        for (int d = 0; d < 4; d++)
        {
            if (HasWall(p, d)) continue;
            Vector2Int n = p + Dir.Vec[d];
            if (InBounds(n)) yield return n;
        }
    }

    /// Breadth-first search from origin; fills DistanceFromStart on every cell.
    public void ComputeDistances(Vector2Int origin)
    {
        foreach (var c in AllCells()) c.DistanceFromStart = -1;
        var queue = new Queue<Vector2Int>();
        Get(origin).DistanceFromStart = 0;
        queue.Enqueue(origin);
        MaxDistance = 0;
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            int dist = Get(cur).DistanceFromStart;
            foreach (var n in OpenNeighbors(cur))
            {
                var nc = Get(n);
                if (nc.DistanceFromStart >= 0) continue;
                nc.DistanceFromStart = dist + 1;
                MaxDistance = Mathf.Max(MaxDistance, dist + 1);
                queue.Enqueue(n);
            }
        }
    }

    /// Shortest path between two cells (inclusive). Handy for the "player is stuck" hint system.
    public List<Vector2Int> FindPath(Vector2Int from, Vector2Int to)
    {
        var parent = new Dictionary<Vector2Int, Vector2Int>();
        var queue = new Queue<Vector2Int>();
        parent[from] = from;
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (cur == to) break;
            foreach (var n in OpenNeighbors(cur))
            {
                if (parent.ContainsKey(n)) continue;
                parent[n] = cur;
                queue.Enqueue(n);
            }
        }
        var path = new List<Vector2Int>();
        if (!parent.ContainsKey(to)) return path;
        for (var c = to; c != from; c = parent[c]) path.Add(c);
        path.Add(from);
        path.Reverse();
        return path;
    }

    // True if p is within 'buffer' distance of any hallway cell
    public bool IsNearHallway(Vector2Int p, int buffer)
    {
        foreach (var h in Hallways)
            foreach (var c in h.Cells)
             if (Mathf.Abs(c.x - p.x) + Mathf.Abs(c.y - p.y) <= buffer) return true; 
        return false;
    }

    //Every non-hallway cell can be reached from the start without entering a hallway. This guarantees a hallway isn't the only way to the boss
    public bool AllReachableWithoutHallways()
    {
        var seen = new HashSet<Vector2Int>();
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(Start);
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            foreach (var n in OpenNeighbors(cur))
            {
                if (Get(n).IsHallway || !seen.Add(n)) continue;
                queue.Enqueue(n);
            }
        }
        int total = 0;
        foreach (var c in AllCells()) if (!c.IsHallway) total++;
        return seen.Count == total;
    }


    /// Normal cells far enough from the start, for enemy spawning.
    public List<Vector2Int> GetSpawnCandidates(int minDistanceFromStart)
    {
        var list = new List<Vector2Int>();
        foreach (var c in AllCells())
            if (c.Type == RoomType.Normal && c.DistanceFromStart >= minDistanceFromStart)
                list.Add(c.Pos);
        return list;
    }

    /// Text picture of the maze for the Console. S=start, B=boss, $=shop, T=treasure.
    public string ToAscii()
    {
        var sb = new System.Text.StringBuilder();
        for (int y = Height - 1; y >= 0; y--)
        {
            for (int x = 0; x < Width; x++)
                sb.Append(HasWall(new Vector2Int(x, y), 0) ? "+--" : "+  ");
            sb.Append("+\n");
            for (int x = 0; x < Width; x++)
            {
                var c = Cells[x, y];
                sb.Append(HasWall(c.Pos, 3) ? "|" : " ");
                switch (c.Type)
                {
                    case RoomType.Start:    sb.Append("S "); break;
                    case RoomType.Boss:     sb.Append("B "); break;
                    case RoomType.Shop:     sb.Append("$ "); break;
                    case RoomType.Treasure: sb.Append("T "); break;
                    case RoomType.Hallway: sb.Append("= "); break;
                    default:                sb.Append(". "); break;
                }
            }
            sb.Append("|\n");
        }
        for (int x = 0; x < Width; x++) sb.Append("+--");
        sb.Append("+\n");
        return sb.ToString();
    }
}