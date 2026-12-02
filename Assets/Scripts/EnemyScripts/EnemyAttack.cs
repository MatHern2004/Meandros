using Unity.VisualScripting;
using UnityEngine;

public class Damage : MonoBehaviour
{
    public int damage = 10;
    public float cooldown = 1f;
    private float nextAttackTime;
    // For the skeleton attack animation
    [SerializeField] private Animator animator;

    private void OnTriggerEnter(Collider other) 
    {
        Debug.Log("It touched something");
        Debug.Log("THE PLAYER HAS BEEN HIT!");
        PlayerHealth playerScript = other.GetComponentInParent<PlayerHealth>();

        if (playerScript != null && Time.time >= nextAttackTime)
        {
            animator.SetBool("isAttacking", true);
            Debug.Log("NOW WE WAIT!");
            playerScript.TakeDamage(damage);
            nextAttackTime = Time.time + cooldown;
        }
        else
            animator.SetBool("isAttacking", false);
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
