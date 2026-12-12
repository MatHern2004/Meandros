using UnityEngine;

public class Minotaur : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private Transform endPoint;
    [SerializeField] private float chargeSpeed = 15f;

    [Header("Damage")]
    [SerializeField] private Vector3 damageBoxSize = new Vector3(4f, 2f, 2f);
    [SerializeField] private float damageBoxFowardOffset = 1.5f;
    [SerializeField] private int damageAmount = 20;
    // Amount of time needed per footstep
    private float stepTimer = 0.0f;

    [Header("Return")]
    [SerializeField] private float returnSpeed = 5f;
    [SerializeField] private float waitAtEndTime = 3f;
    // For animations
    [SerializeField] private Animator animator;
    // For audio of footsteps
    [SerializeField] private AudioClip[] footSteps;
    // For audio of minotaur charge
    [SerializeField] private AudioClip minotaurCharge;
    // For audio of minotaur hitting charge
    [SerializeField] private AudioClip minotaurDamage;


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
        SetState(State.Waiting);
    }

private void SetState(State newState) {
    currentState = newState;

    // Use different states to help with determining the animation to play

    if (newState == State.Charging) 
    {
        // If the state isn't Cooldown, assume it's for charging
        animator.SetBool("isCharging", newState == State.Charging);
        AudioManager.instance.PlaySoundEffecsClip(minotaurCharge, transform, 0.3f);
    }

    
    if (newState == State.Cooldown)
    {
        // Otherwise, set the animation bool for Cooldown if it is that
        AudioManager.instance.PlaySoundEffecsClip(minotaurDamage, transform, 0.8f);
    }

    // Attack the player if the cooldown state is true and they hit the target
    animator.SetBool("isCooldown", newState == State.Cooldown);

    // Set animation bool for Returning if we are going to return
    animator.SetBool("isBacking",  newState == State.Returning);
}

    public void StartCharge() {
        if (currentState != State.Waiting) {
            return;
        }

        hasDamagedPlayer = false;
        SetState(State.Charging);
    }

    private void Update() {
        switch (currentState) {
            case State.Charging:
                ChargeForward();
                // Play the minoatur footsteps at a faster inteveral during the run
                HandleFootsteps(0.05f);
                CheckForPlayerHit();
                break;

            case State.Returning:
                ReturnHome();
                // Play the minotaur footstep sound effects at a slower interval during the run
                HandleFootsteps(0.5f);
                break;
            
            case State.Cooldown:
                // To stop the charging animation properly
                animator.SetBool("isCharging", false);
                break;
        }
    }

    private void ChargeForward() {
        // Play the charge sound effect for the minotaur
        transform.position = Vector3.MoveTowards(
            transform.position,
            endPoint.position,
            chargeSpeed * Time.deltaTime
        );

        if (Vector3.Distance(transform.position, endPoint.position) < 0.1f) {
            SetState(State.Cooldown);
            Invoke(nameof(BeginReturn), waitAtEndTime);
        }
    }

    private void BeginReturn() {
        SetState(State.Returning);
    }

    private void CheckForPlayerHit() {
        if (hasDamagedPlayer)
        {
            return;
        }

        Vector3 boxCenter = transform.position + transform.forward * damageBoxFowardOffset;

        Collider[] hits = Physics.OverlapBox(
            boxCenter,
            damageBoxSize * 0.5f,
            transform.rotation
        );

        foreach (Collider hit in hits) {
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
            SetState(State.Waiting);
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

private void HandleFootsteps(float interval) 
{
    // StepTimer used to provide a second or two per footstep sound effect
    stepTimer -= Time.deltaTime;
    // If step timer is less than 0, than play the sound effect per interval
    if (stepTimer <= 0f) {
        AudioManager.instance.PlayRandomSoundEffecsClip(footSteps, transform, 1);
        stepTimer = interval;
    }
}
}