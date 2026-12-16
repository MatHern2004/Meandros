using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class PauseTrigger : MonoBehaviour
{
    [SerializeField] private string titleSceneName = "TitleScreen";

    private void Update()
    {
        if (GameOverController.isGameOver) return;

        if (Keyboard.current != null &&
            (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame))
        {
            if (!TitleScreenUI.isReturningFromPause)
            {
                PauseToTitleScreen();
            }
            else
            {
                ResumeFromTitleScreen();
            }
        }
    }

    public void PauseToTitleScreen()
    {
        TitleScreenUI.isReturningFromPause = true;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(titleSceneName, LoadSceneMode.Additive);
    }

    public void ResumeFromTitleScreen()
    {
        TitleScreenUI.isReturningFromPause = false;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SceneManager.UnloadSceneAsync(titleSceneName);
    }
}