using UnityEngine;

public class Minotaur : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private Transform endPoint;
    [SerializeField] private float chargeSpeed = 15f;

    [Header("Damage")]
    [SerializeField] private Vector3 damageBoxSize = new Vector3(4f, 2f, 2f);
    [SerializeField] private float damageBoxFowardOffset = 1.5f;
    [SerializeField] private LayerMask playerLayer;
    [SerializeField] private int damageAmount = 20;

    [Header("Return")]
    [SerializeField] private float returnSpeed = 5f;
    [SerializeField] private float waitAtEndTime = 3f;

    private enum State {
        Waiting,
        Charging,
        Cooldown,
        Returning
    }

    private State currentState;
    private bool hasDamagedPlayer = false;
    private Vector3 homePosition;

    private void Start() {
        homePosition = transform.position;
        currentState = State.Waiting;
    }

    public void StartCharge() {
        if (currentState != State.Waiting) {
            return;
        }

        hasDamagedPlayer = false;
        currentState = State.Charging;
    }

    private void Update() {
        switch (currentState) {
            case State.Charging:
                ChargeForward();
                CheckForPlayerHit();
                break;
            
            case State.Returning:
                ReturnHome();
                break;
        }
    }

    private void ChargeForward() {
        transform.position = Vector3.MoveTowards(
            transform.position,
            endPoint.position,
            chargeSpeed * Time.deltaTime
        );

        if (Vector3.Distance(transform.position, endPoint.position) < 0.1f) {
            currentState = State.Cooldown;
            Invoke(nameof(BeginReturn), waitAtEndTime);
        }
    }

    private void BeginReturn() {
        currentState = State.Returning;
    }

    private void CheckForPlayerHit() {
        if (hasDamagedPlayer) {
            return;
        }
        Vector3 boxCenter = transform.position + transform.forward * damageBoxFowardOffset;

        Collider[] hits = Physics.OverlapBox(
            boxCenter,
            damageBoxSize * 0.5f,
            transform.rotation
        );

        foreach(Collider hit in hits) {
            PlayerHealth playerHealth = hit.GetComponentInParent<PlayerHealth>();

            if (playerHealth != null) {
                playerHealth.TakeDamage(damageAmount);

                hasDamagedPlayer = true;
                break;
            }
        }
    }

    private void ReturnHome() {
        transform.position = Vector3.MoveTowards(
            transform.position,
            homePosition,
            returnSpeed * Time.deltaTime
        );

        if (Vector3.Distance(transform.position, homePosition) < 0.1f) {
            currentState = State.Waiting;
        }
    }

    private void OnDrawGizmosSelected() {
        Gizmos.color = Color.red;

        Vector3 boxCenter = transform.position + transform.forward * damageBoxFowardOffset;

        Gizmos.matrix = Matrix4x4.TRS(
            boxCenter,
            transform.rotation,
            Vector3.one
        );

        Gizmos.DrawWireCube(
            Vector3.zero,
            damageBoxSize
        );
    }
}
