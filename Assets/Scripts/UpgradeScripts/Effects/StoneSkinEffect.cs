using UnityEngine; 

// Obtain components from the PlayerUpgrades
[RequireComponent(typeof(PlayerUpgrades))]
// Public class for the StoneSkinEffect
public class StoneSkinEffect : MonoBehaviour
{
    // The player doesn't have any resistance set up yet
    [SerializeField] private float minimumResitance = 0.0f;
    // The player can have a resistance for 
    [SerializeField] private float maximumResistance = 3.0f;
    // Upgrade symbol to hold upgrades
    private PlayerUpgrades upgrades;
    // PlayerHealth data
    public PlayerHealth data;
    // Remove resistance if there is a debug present
    private float lastResistance = -1f;

    // Initialize upgrades and data
    private void Start()
    {
        upgrades = GetComponent<PlayerUpgrades>();
        if (data == null)
            data = GetComponent<PlayerHealth>();
    }

    private void LateUpdate()
    {
        // If data is null end the program
        if (data == null) 
            return;

        // Total of all Stone Skin upgrades picked up (each stack adds its value)
        float level = upgrades.GetTotal(UpgradeType.DamageReduction);
        // Clamp level that prevents the resistance from going under or above the provided level
        level = Mathf.Clamp(level, minimumResitance, maximumResistance);

        // Only tell PlayerHealth when it actually changes
        if (level != lastResistance)
        {
            // Inform the resistance level if it's avaialble
            data.setResistance(level);
            // Set the level
            lastResistance = level;
        }
    }
}