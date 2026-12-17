using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using TMPro;

public class TitleScreenUI : MonoBehaviour
{
    public static bool isReturningFromPause = false;

    [Header("Scene Settings")]
    [SerializeField] private string gameplaySceneName = "Meandros";
    [SerializeField] private string titleSceneName = "TitleScreen";

    [Header("UI References")]
    [SerializeField] private TMP_Text playButtonText;
    [SerializeField] private string enterLabel = "TITLE SCREEN";
    [SerializeField] private string resumeLabel = "RESUME";
    [SerializeField] private string defaultButtonLabel = "ENTER";

    private void OnEnable()
    {
        UpdateButtonLabel();
        HandleAdditiveSceneComponents();
    }

    private void UpdateButtonLabel()
    {
        if (playButtonText != null)
        {
            playButtonText.text = isReturningFromPause ? resumeLabel : enterLabel;
        }
    }

    private void HandleAdditiveSceneComponents()
    {
        if (!isReturningFromPause) return;

        // Ensure TitleScreen Canvas renders and receives clicks above PlayerHUD
        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.sortingOrder = 100;
        }

        // Disable TitleScreen's Camera so we don't render two cameras
        Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
        foreach (Camera cam in cameras)
        {
            if (cam.gameObject.scene.name == titleSceneName)
            {
                cam.gameObject.SetActive(false);
            }
        }

        // Only disable TitleScreen's EventSystem if Meandros already has one active
        EventSystem[] eventSystems = FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
        if (eventSystems.Length > 1)
        {
            foreach (EventSystem es in eventSystems)
            {
                if (es.gameObject.scene.name == titleSceneName)
                {
                    es.gameObject.SetActive(false);
                }
            }
        }
    }

    public void StartGame()
    {
        if (isReturningFromPause)
        {
            isReturningFromPause = false;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            SceneManager.UnloadSceneAsync(titleSceneName);
        }
        else
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(gameplaySceneName);
        }
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}