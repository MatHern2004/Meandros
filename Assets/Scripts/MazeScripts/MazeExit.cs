using UnityEngine;

// The trigger at the end node, created by MazeBuilder (maze.Exit). Fires once when the player reaches it
// MazeBuilder connects this event to its configured exit scene when it creates the trigger.
// Set Locked = true to keep the exit shut until something happens, such as a key, mobs dead, timer, etc
public class MazeExit : MonoBehaviour
{
    public bool Locked;
    public event System.Action<MazeExit> PlayerReached;

    bool fired;

    void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;

        Matrix4x4 previousMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Locked ? Color.red : Color.magenta;
        Gizmos.DrawWireCube(box.center, box.size);
        Gizmos.matrix = previousMatrix;

        Bounds bounds = box.bounds;
        Vector3 top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        Vector3 marker = top + Vector3.up * 0.75f;
        Gizmos.DrawLine(top, marker);
        Gizmos.DrawSphere(marker, 0.4f);
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(marker, 0.16f);
    }

    void OnTriggerEnter(Collider other)
    {
        if (Locked || fired) return;
        if (!other.CompareTag("Player") && other.GetComponentInParent<CharacterController>() == null) return;
        fired = true;
        Debug.Log("Exit reacher.");
        PlayerReached?.Invoke(this);
    }
}