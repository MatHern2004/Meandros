using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameOverController : MonoBehaviour
{
    public static bool isGameOver = false;

    [Header("Panel & Scene Settings")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private string gameplaySceneName = "Meandros";
    [SerializeField] private string titleSceneName = "TitleScreen";

    [Header("SLAIN Slam Animation")]
    [SerializeField] private RectTransform slainTransform;
    [SerializeField] private CanvasGroup slainCanvasGroup;
    [SerializeField] private float slamStartScale = 2.8f;
    [SerializeField] private float slamPeakScale = 1.2f;
    [SerializeField] private float slamDuration = 0.45f;
    [SerializeField] private float shrinkDuration = 0.65f;

    [Header("Impact Shake & Audio (Optional)")]
    [SerializeField] private RectTransform shakeContainer;
    [SerializeField] private float shakeMagnitude = 14f;
    [SerializeField] private float shakeDuration = 0.3f;
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip gameOverSlamClip;

    [Header("Elements Fade-In")]
    [SerializeField] private CanvasGroup[] fadeInGroups;
    [SerializeField] private float fadeDuration = 0.6f;

    private Vector3 targetSlainScale;
    private Vector2 originalContainerPos;

    private void Awake()
    {
        isGameOver = false;

        if (slainTransform != null)
            targetSlainScale = slainTransform.localScale;

        if (shakeContainer != null)
            originalContainerPos = shakeContainer.anchoredPosition;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);
    }

    public void TriggerGameOver()
    {
        if (isGameOver) return;

        isGameOver = true;
        TitleScreenUI.isReturningFromPause = false;

        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            StartCoroutine(PlayGameOverSequence());
        }
    }

    private IEnumerator PlayGameOverSequence()
    {
        if (slainTransform != null)
            slainTransform.localScale = targetSlainScale * slamStartScale;

        if (slainCanvasGroup != null)
            slainCanvasGroup.alpha = 0f;

        foreach (CanvasGroup group in fadeInGroups)
        {
            if (group != null)
            {
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
        }

        // 1. Heavy slam down
        float elapsed = 0f;
        while (elapsed < slamDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / slamDuration);
            float easeIn = t * t * t;

            if (slainTransform != null)
                slainTransform.localScale = targetSlainScale * Mathf.Lerp(slamStartScale, slamPeakScale, easeIn);

            if (slainCanvasGroup != null)
                slainCanvasGroup.alpha = Mathf.Clamp01(t * 2.5f);

            yield return null;
        }

        if (shakeContainer != null && shakeMagnitude > 0f)
            StartCoroutine(DoImpactShake());

        if (sfxSource != null && gameOverSlamClip != null)
            sfxSource.PlayOneShot(gameOverSlamClip);

        // 2. Settle to resting size
        elapsed = 0f;
        while (elapsed < shrinkDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / shrinkDuration);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);

            if (slainTransform != null)
                slainTransform.localScale = targetSlainScale * Mathf.Lerp(slamPeakScale, 1f, easeOut);

            yield return null;
        }

        if (slainTransform != null)
            slainTransform.localScale = targetSlainScale;

        // 3. Fade in borders, buttons, and volume slider
        elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.Clamp01(elapsed / fadeDuration);

            foreach (CanvasGroup group in fadeInGroups)
            {
                if (group != null)
                    group.alpha = alpha;
            }

            yield return null;
        }

        foreach (CanvasGroup group in fadeInGroups)
        {
            if (group != null)
            {
                group.alpha = 1f;
                group.interactable = true;
                group.blocksRaycasts = true;
            }
        }
    }

    private IEnumerator DoImpactShake()
    {
        float elapsed = 0f;
        while (elapsed < shakeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float damper = 1f - (elapsed / shakeDuration);
            shakeContainer.anchoredPosition = originalContainerPos + (Random.insideUnitCircle * (shakeMagnitude * damper));
            yield return null;
        }

        shakeContainer.anchoredPosition = originalContainerPos;
    }

    public void TryAgain()
    {
        isGameOver = false;
        TitleScreenUI.isReturningFromPause = false;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SceneManager.LoadScene(gameplaySceneName);
    }

    public void ReturnToTitleScreen()
    {
        isGameOver = false;
        TitleScreenUI.isReturningFromPause = false;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(titleSceneName);
    }
}