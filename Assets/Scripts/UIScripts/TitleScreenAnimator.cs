using System.Collections;
using UnityEngine;

public class TitleScreenAnimator : MonoBehaviour
{
    [Header("Title Slam & Settle")]
    [SerializeField] private RectTransform titleTransform;
    [SerializeField] private CanvasGroup titleCanvasGroup;
    [SerializeField] private float slamStartScale = 3.2f;
    [SerializeField] private float slamPeakScale = 1.35f;
    [SerializeField] private float slamDuration = 1.8f;
    [SerializeField] private float shrinkDuration = 2.6f;

    [Header("Impact Shake & Audio")]
    [SerializeField] private RectTransform shakeContainer;
    [SerializeField] private float shakeMagnitude = 12f;
    [SerializeField] private float shakeDuration = 0.35f;
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip slamClip;

    [Header("UI Elements Fade-In")]
    [SerializeField] private CanvasGroup[] fadeInGroups;
    [SerializeField] private float fadeDelayAfterSlam = 0.05f;
    [SerializeField] private float fadeDuration = 0.75f;

    private Vector3 targetTitleScale;
    private Vector2 originalContainerPos;

    private void Awake()
    {
        if (titleTransform != null)
            targetTitleScale = titleTransform.localScale;

        if (shakeContainer != null)
            originalContainerPos = shakeContainer.anchoredPosition;
    }

    private void Start()
    {
        // If opened as a pause overlay, skip the slam animation and show everything immediately
        if (TitleScreenUI.isReturningFromPause)
        {
            if (titleTransform != null)
                titleTransform.localScale = targetTitleScale;

            if (titleCanvasGroup != null)
                titleCanvasGroup.alpha = 1f;

            foreach (CanvasGroup group in fadeInGroups)
            {
                if (group != null)
                {
                    group.alpha = 1f;
                    group.interactable = true;
                    group.blocksRaycasts = true;
                }
            }
            return;
        }

        // Normal startup: hide everything on frame 1 before the slam
        if (titleTransform != null)
            titleTransform.localScale = targetTitleScale * slamStartScale;

        if (titleCanvasGroup != null)
            titleCanvasGroup.alpha = 0f;

        foreach (CanvasGroup group in fadeInGroups)
        {
            if (group != null)
            {
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
        }

        StartCoroutine(PlayIntroSequence());
    }

    private IEnumerator PlayIntroSequence()
    {
        // 1. Slam down from large & transparent to heavy impact scale
        float elapsed = 0f;
        while (elapsed < slamDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / slamDuration);
            float easeIn = t * t * t;

            if (titleTransform != null)
            {
                float currentScale = Mathf.Lerp(slamStartScale, slamPeakScale, easeIn);
                titleTransform.localScale = targetTitleScale * currentScale;
            }

            if (titleCanvasGroup != null)
                titleCanvasGroup.alpha = Mathf.Clamp01(t * 2.5f);

            yield return null;
        }

        // Trigger impact shake and slam sound on the exact frame it hits
        if (shakeContainer != null && shakeMagnitude > 0f)
            StartCoroutine(DoImpactShake());

        if (sfxSource != null && slamClip != null)
            sfxSource.PlayOneShot(slamClip);

        // 2. Gradually shrink and settle from slamPeakScale to resting 1.0x size
        elapsed = 0f;
        while (elapsed < shrinkDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / shrinkDuration);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);

            if (titleTransform != null)
            {
                float currentScale = Mathf.Lerp(slamPeakScale, 1f, easeOut);
                titleTransform.localScale = targetTitleScale * currentScale;
            }

            yield return null;
        }

        if (titleTransform != null)
            titleTransform.localScale = targetTitleScale;

        // 3. Fade in borders, Enter button, and volume slider
        if (fadeDelayAfterSlam > 0f)
            yield return new WaitForSecondsRealtime(fadeDelayAfterSlam);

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
            Vector2 offset = Random.insideUnitCircle * (shakeMagnitude * damper);
            shakeContainer.anchoredPosition = originalContainerPos + offset;
            yield return null;
        }

        shakeContainer.anchoredPosition = originalContainerPos;
    }
}