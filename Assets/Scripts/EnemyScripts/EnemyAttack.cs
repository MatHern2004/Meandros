using Unity.VisualScripting;
using UnityEngine;

public class Damage : MonoBehaviour
{
    public int damage = 10;
    public float cooldown = 1f;
    private float nextAttackTime;

    private void OnTriggerEnter(Collider other) {
        Debug.Log("It touched something");
        PlayerHealth playerScript = other.GetComponentInParent<PlayerHealth>();

        if (playerScript != null && Time.time >= nextAttackTime)
        {
            playerScript.TakeDamage(damage);
            nextAttackTime = Time.time + cooldown;
        }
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
