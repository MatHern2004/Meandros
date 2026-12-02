using UnityEngine;

public class Damage : MonoBehaviour
{
    public int damage = 10;
    public float cooldown = 1f;
    [SerializeField] private Animator animator;
    // Time required for the next attack
    private float nextAttackTime;

    // At the beginning of script initialization
    private void Awake()
    {
        // Safe guard for the animator if its null
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    // Trigger that is running as long as the skeleton collides with something
    private void OnTriggerStay(Collider other)
    {
        // Assume the player will be this other component
        var player = other.GetComponentInParent<PlayerHealth>();
        // Unless they are null, then end the trigger
        if (player == null) return;

        // Loop the attack animation, which is set to loop in the animator 
        animator.SetBool("isAttacking", true);

        // Delay the attack by a few seconds, modifiable
        if (Time.time >= nextAttackTime)
        {
            player.TakeDamage(damage);
            nextAttackTime = Time.time + cooldown;
        }
    }

    // Once the player leaves the trigger exit, the skeleton stops attacking and begins marching forward
    private void OnTriggerExit(Collider other)
    {
        // If the player's health component is not null, keep attacking
        if (other.GetComponentInParent<PlayerHealth>() != null)
            animator.SetBool("isAttacking", false);
    }

    // Update player's walking animation as they move
    private void Update()
    {
        animator.SetBool("isWalking", transform.hasChanged);
        transform.hasChanged = false;
    }
}