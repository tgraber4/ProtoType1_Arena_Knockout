using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;

public class PauseManager : MonoBehaviour
{
    [Header("UI Reference")]
    public GameObject pauseMenuUI;

    [Header("Settings")]
    public KeyCode toggleKey = KeyCode.Escape;
    public bool hideOnStart = true;

    public static bool isPaused = false;

    void Start()
    {
        // Hide the pause menu at the start of the scene if enabled
        if (pauseMenuUI != null && hideOnStart)
        {
            pauseMenuUI.SetActive(false);
        }

        // Ensure normal time and unpaused state on scene load
        Time.timeScale = 1f;
        isPaused = false;
    }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            if (isPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }
    }

    public void Resume()
    {
        pauseMenuUI.SetActive(false);

        // Clear UI focus so buttons don't stay stuck in the "Selected" state
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        Time.timeScale = 1f; // Restore normal speed
        isPaused = false;
    }

    public void Pause()
    {
        pauseMenuUI.SetActive(true);
        Time.timeScale = 0f; // Freeze game time
        isPaused = true;
    }

    public void LoadMainMenu()
    {
        // Always reset timeScale and UI focus before leaving the scene
        Time.timeScale = 1f;
        isPaused = false;

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        SceneManager.LoadScene("MainMenu");
    }

    public void QuitGame()
    {
        Debug.Log("Quitting game...");
        Application.Quit();
    }
}