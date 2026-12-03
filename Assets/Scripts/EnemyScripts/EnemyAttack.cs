using UnityEngine;

public class Damage : MonoBehaviour
{
    public int damage = 10;
    public float cooldown = 1f;
    [SerializeField] private Animator animator;
    // Time required for the next attack
    private float nextAttackTime;
    // Footsteps for the skeleton
    [SerializeField] private AudioClip[] footSteps;
    // Amount of time needed per footstep
    private float stepTimer = 0.0f;
    // Sword swing sound for the skeleton
    [SerializeField] private AudioClip swordSwing;
    // Skeleton laugh every 2 minutes or so
    [SerializeField] private AudioClip laugh;
    // Amount of time needed per laugh
    private float laughTimer = 0.0f;
    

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

        animator.SetBool("isAttacking", true);

        // Delay the attack by a few seconds, modifiable
        if (Time.time >= nextAttackTime)
        {
            AudioManager.instance.PlaySoundEffecsClip(swordSwing, transform, 1);
            // Loop the attack animation, which is set to loop in the animator 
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
        // Skeleton sounds for movement with a cooldown
        if (Time.time >= stepTimer && transform.hasChanged)
        {
            AudioManager.instance.PlayRandomSoundEffecsClip(footSteps, transform, 1);   
            stepTimer = Time.time + 0.55f;  
        }
        animator.SetBool("isWalking", transform.hasChanged);
        // Play a random sound effect for each step taken by the skeleton
        transform.hasChanged = false;

        // Skeleton will laugh around every 20 seconds
        if (Time.time >= laughTimer)
        {
            AudioManager.instance.PlaySoundEffecsClip(laugh, transform, 1);
            laughTimer = Time.time + 20.0f;
        }
    }
}