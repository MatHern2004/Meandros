using UnityEngine;

public class MazeHallway : MonoBehaviour
{
    public int Id {get; private set;}
    public int LengthCells { get; private set;}
    public float LengthMeters {get; private set;}
    // The two ends, each points forward axis face down the hallway towards the other end
    public MazeSpawnPoint EndA {get; private set;}
    public MazeSpawnPoint EndB {get; private set;}
    public bool PlayerInside => insideCount > 0;

    // this hallway, end the plahyer came from, and the other end
    public event System.Action<MazeHallway, MazeSpawnPoint, MazeSpawnPoint> PlayerEntered;
    public event System.Action<MazeHallway> PlayerLeft;

    int insideCount;

    public void Init( int id, int LengthCells, float LengthMeters, MazeSpawnPoint endA, MazeSpawnPoint endB )
    {
        this.Id = id;
        this.LengthCells = LengthCells;
        this.LengthMeters = LengthMeters;
        this.EndA = endA;
        this.EndB = endB;
    }

    public MazeSpawnPoint GetNearEnd(Vector3 worldPos)
    {
        float a = (worldPos - EndA.transform.position).sqrMagnitude;
        float b = (worldPos - EndB.transform.position).sqrMagnitude;

        return a <= b ? EndA : EndB; 
    }

    public MazeSpawnPoint GetFarEnd(Vector3 worldPos)
    {
        return GetNearEnd(worldPos) == EndA ? EndB : EndA;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;
        insideCount++;
        if (insideCount != 1) return;
        var near = GetNearEnd(other.transform.position);
        PlayerEntered?.Invoke(this, near, near == EndA ? EndB : EndA);

    }

    void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other) || insideCount == 0) return;
        insideCount--;
        if (insideCount == 0) PlayerLeft?.Invoke(this);
    }

    static bool IsPlayer(Collider c)
    {
        return c.CompareTag("Player") || c.GetComponentInParent<CharacterController>() != null;
    }
}