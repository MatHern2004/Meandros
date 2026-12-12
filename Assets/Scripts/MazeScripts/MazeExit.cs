using UnityEngine;

// The trigger at the end node, created by MazeBuilder (maze.Exit). Fires once when the player reaches it
// Connect it inside MazeBuilt: maze.MazeBuilt += m => m.Exit.PlayerReached += exit {win screen / load next floor};
// Set Locked = true to keep the exit shut until something happens, such as a key, mobs dead, timer, etc
public class MazeExit : MonoBehaviour
{
    public bool Locked;
    public event System.Action<MazeExit> PlayerReached;

    bool fired;

    void OnTriggerEnter(Collider other)
    {
        if (Locked || fired) return;
        if (!other.CompareTag("Player") && other.GetComponentInParent<CharacterController>() == null) return;
        fired = true;
        Debug.Log("Exit reacher.");
        PlayerReached?.Invoke(this);
    }
}