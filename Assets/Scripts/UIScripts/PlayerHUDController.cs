using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class PlayerHUDController : MonoBehaviour
{
    [Header("Health UI")]
    [SerializeField] private Slider healthSlider;
    [SerializeField] private Slider damageTrailSlider;
    [SerializeField] private Image healthFillImage;
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private RectTransform healthBarContainer;

    [Header("Smooth Lerp & Ghost Trail")]
    [SerializeField] private float mainLerpSpeed = 14f;
    [SerializeField] private float trailDelay = 0.35f;
    [SerializeField] private float trailLerpSpeed = 4.5f;

    [Header("Hit Shake")]
    [SerializeField] private float hitShakeMagnitude = 5f;
    [SerializeField] private float hitShakeDuration = 0.16f;

    [Header("Low Health Pulse (<= 25%)")]
    [SerializeField] private float lowHealthThreshold = 0.25f;
    [SerializeField] private Color normalHealthColor = new Color(0.55f, 0.11f, 0.11f, 1f); // #8C1D1D
    [SerializeField] private Color lowHealthBrightColor = new Color(0.92f, 0.18f, 0.18f, 1f);
    [SerializeField] private float pulseSpeed = 6f;

    [Header("Navigation")]
    [SerializeField] private string titleSceneName = "TitleScreen";

    private float targetHealth;
    private float currentMaxHealth = 100f;
    private float trailTimer;
    private bool initialized;
    private Vector2 originalBarPos;
    private Coroutine shakeRoutine;

    private void Awake()
    {
        if (healthBarContainer != null)
            originalBarPos = healthBarContainer.anchoredPosition;
    }

    private void Update()
    {
        if (!initialized) return;

        // 1. Smoothly animate main crimson health bar
        if (healthSlider != null)
        {
            healthSlider.value = Mathf.Lerp(healthSlider.value, targetHealth, Time.deltaTime * mainLerpSpeed);
            if (Mathf.Abs(healthSlider.value - targetHealth) < 0.05f)
                healthSlider.value = targetHealth;
        }

        // 2. Delayed Souls-like ghost trail bar
        if (damageTrailSlider != null)
        {
            if (damageTrailSlider.value > targetHealth)
            {
                if (trailTimer > 0f)
                {
                    trailTimer -= Time.deltaTime;
                }
                else
                {
                    damageTrailSlider.value = Mathf.Lerp(damageTrailSlider.value, targetHealth, Time.deltaTime * trailLerpSpeed);
                    if (Mathf.Abs(damageTrailSlider.value - targetHealth) < 0.05f)
                        damageTrailSlider.value = targetHealth;
                }
            }
            else
            {
                // Snap upward immediately if healed
                damageTrailSlider.value = targetHealth;
            }
        }

        // 3. Low-health pulse when <= 25% HP
        if (healthFillImage != null && currentMaxHealth > 0f)
        {
            float ratio = targetHealth / currentMaxHealth;
            if (ratio > 0f && ratio <= lowHealthThreshold)
            {
                float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
                healthFillImage.color = Color.Lerp(normalHealthColor, lowHealthBrightColor, pulse);
            }
            else
            {
                healthFillImage.color = normalHealthColor;
            }
        }
    }

    // Call this from player health script whenever health initializes or changes
    public void UpdateHealth(float currentHealth, float maxHealth)
    {
        currentMaxHealth = Mathf.Max(1f, maxHealth);
        float clampedHealth = Mathf.Clamp(currentHealth, 0f, currentMaxHealth);

        if (healthSlider != null)
            healthSlider.maxValue = currentMaxHealth;

        if (damageTrailSlider != null)
            damageTrailSlider.maxValue = currentMaxHealth;

        // First call on Start(): snap immediately with no shake or trail
        if (!initialized)
        {
            initialized = true;
            targetHealth = clampedHealth;

            if (healthSlider != null)
                healthSlider.value = clampedHealth;

            if (damageTrailSlider != null)
                damageTrailSlider.value = clampedHealth;
        }
        else
        {
            bool tookDamage = clampedHealth < targetHealth;
            targetHealth = clampedHealth;

            if (tookDamage)
            {
                trailTimer = trailDelay;
                TriggerBarShake();
            }
        }

        if (healthText != null)
        {
            healthText.text = $"{Mathf.CeilToInt(clampedHealth)} / {Mathf.CeilToInt(currentMaxHealth)}";
        }
    }

    private void TriggerBarShake()
    {
        if (healthBarContainer == null) return;

        if (shakeRoutine != null)
            StopCoroutine(shakeRoutine);

        shakeRoutine = StartCoroutine(ShakeHealthBar());
    }

    private IEnumerator ShakeHealthBar()
    {
        float elapsed = 0f;
        while (elapsed < hitShakeDuration)
        {
            elapsed += Time.deltaTime;
            float damper = 1f - (elapsed / hitShakeDuration);
            Vector2 offset = Random.insideUnitCircle * (hitShakeMagnitude * damper);
            healthBarContainer.anchoredPosition = originalBarPos + offset;
            yield return null;
        }

        healthBarContainer.anchoredPosition = originalBarPos;
        shakeRoutine = null;
    }

    public void PauseToTitleScreen()
    {
        TitleScreenUI.isReturningFromPause = true;
        SceneManager.LoadScene(titleSceneName);
    }
}