using UnityEngine;

public class HallwayTrigger : MonoBehaviour
{
    [SerializeField] private Minotaur minotaur;

    private void OnTriggerEnter(Collider other) {
        if (other.CompareTag("Player")) {
            minotaur.StartCharge();
        }
    }
}
