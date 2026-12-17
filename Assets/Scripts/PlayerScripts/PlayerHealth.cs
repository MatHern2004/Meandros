using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class PlayerHealth : MonoBehaviour
{

    // Player Health Points
    [SerializeField] private float Health = 100;
    // Damage taken from a weaker enemy
    [SerializeField] private int weakDamage = 10;
    // Damage taken from a normal enemy
    [SerializeField] private int normalDamage = 25;
    // Damage taken from a strong enemy
    [SerializeField] private int heavyDamge = 40;
    
    // Health recovery for a small amount of health
    [SerializeField] private int smallHealing = 25;
    //Health recovery for a normal amount of health 
    [SerializeField] private int nomralHealing = 50;
    // Health recovery for a large amount of health
    [SerializeField] private int largeHealing = 75;

    // Audio for Damage
    [SerializeField] private AudioClip[] hurtSounds;
    // Audio for Sword Hit
    [SerializeField] private AudioClip swordHit;
    // Audio for Critical Damage
    [SerializeField] private AudioClip criticalDamage;
    // Audio for healing from a small item
    [SerializeField] private AudioClip smallHeal;
    // Audio for healing from a large item
    [SerializeField] private AudioClip bigHeal;

    [SerializeField] private PlayerHUDController hud;
    public Image healthImpact;

    // Alpha value that is set each time we are hit to show the blood
    [SerializeField] private float hitAlpha = 0.7f;
    // Hold time for how long the damage indicator should remain up
    [SerializeField] private float holdTime = 0.3f;
    // Fade time showing how long the red screen should remain on screen for
    [SerializeField] private float fadeTime = 1.5f;
    // Corutine to run the statement for a certain number of times
    private Coroutine fadeRoutine;
    private bool isDead = false;
    // Float value for the resistance level
    private float resistance = 0.0f;
    // For activating the resistance
    private bool resistanceActicated = false;

    private void Start()
    {
        if (hud == null)
            hud = FindAnyObjectByType<PlayerHUDController>();

        if (hud != null)
            hud.UpdateHealth(Health, 100f);
    }

    // Function used for when the player takes damage
    public void TakeDamage(float damage)
    {
        if (isDead) return;

        switch (resistance)
        {
            case 1:
                damage = damage - damage * 0.1f;
                break;
            case 2:
                damage = damage - damage * 0.2f;
                break;
            case 3: 
                damage = damage - damage * 0.3f;
                break;
            default:
                Debug.Log("This shouldn't appear, else an error has occurred.");
                break;
        }

        // Reduce the damage of the player by how much damage they take
        Health -= damage;
        if (Health < 0)
            Health = 0;

        // Play the sound of a sword hitting and a hurt sound, it's cutting basically
        if (AudioManager.instance != null)
        {
            AudioManager.instance.PlaySoundEffecsClip(swordHit, transform, 1);
            AudioManager.instance.PlayRandomSoundEffecsClip(hurtSounds, transform, 1);
        }

        // Each time the player is hit show a red damage indicator on their screeen
        if (healthImpact != null)
            ShowHitEffect();

        // Update the HUD after taking damage!
        if (hud == null)
            hud = FindAnyObjectByType<PlayerHUDController>();
        if (hud != null)
            hud.UpdateHealth(Health, 100f);

        if (Health <= 0)
        {
            isDead = true;

            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }

            if (healthImpact != null)
                SetImpactAlpha(0f);

            GameOverController gameOver = FindFirstObjectByType<GameOverController>();
            if (gameOver != null)
                gameOver.TriggerGameOver();
        }
    }

    // Function used for when the player heals themselves
    void HealHealth()
    {
        
    }

    // Show the hit effect for taking damage
    private void ShowHitEffect() 
    {
        // If the fadeRoutine doesn't exist, stop it
        if (fadeRoutine != null) 
        {
            StopCoroutine(fadeRoutine);
        }
        // Otherwise, start showing the damage indicator for a few second after taking a hit
        fadeRoutine = StartCoroutine(FadeHitEffect());
    }

    private IEnumerator FadeHitEffect() 
    
    {
        // Set the impact to 0.5f
        SetImpactAlpha(hitAlpha);
        // Wait for a few seconds
        yield return new WaitForSeconds(holdTime);

        // Fade time t
        float t = 0f;
        while (t < fadeTime) 
        {
            t += Time.deltaTime;
            // Set the impact between hitAlpha and 0f, within an alloted time
            SetImpactAlpha(Mathf.Lerp(hitAlpha, 0f, t / fadeTime));
            yield return null;
        }

        // Once done, reset the damage indicator overlay to 0
        SetImpactAlpha(0f);
        fadeRoutine = null;
    }

    // Quick function to reference the impact Alpha for ease of use
    private void SetImpactAlpha(float a)
    {
        Color c = healthImpact.color;
        c.a = a;
        healthImpact.color = c;
    }

    // Return the setResistanceLevel and allow other scripts to use it
    public void setResistance(float resistanceLevel)
    {
        resistance = resistanceLevel;
    }

    // Boolean to set resistance
    public void setResistanceBool(bool resBool)
    {
        resistanceActicated = resBool;
    }
}