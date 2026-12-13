using UnityEngine;

public class HallwayTrigger : MonoBehaviour
{
    [SerializeField] private Minotaur minotaur;
    private bool playerInside;

    public void AssignMinotaur(Minotaur target) {
        minotaur = target;
        TryStartCharge();
    }

    private void OnTriggerEnter(Collider other) {
        if (!IsPlayer(other)) {
            return;
        }

        playerInside = true;
        TryStartCharge();
    }

    private void OnTriggerExit(Collider other) {
        if (IsPlayer(other)) {
            playerInside = false;
        }
    }

    private void TryStartCharge() {
        if (!playerInside || minotaur == null) {
            return;
        }

        minotaur.QueueCharge(transform);
    }

    private static bool IsPlayer(Collider other) {
        return other.CompareTag("Player") || other.GetComponentInParent<CharacterController>() != null;
    }
}
