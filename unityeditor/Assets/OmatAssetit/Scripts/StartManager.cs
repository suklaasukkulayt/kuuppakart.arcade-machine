using UnityEngine;
using UnityEngine.SceneManagement;

public class StartMenuManager : MonoBehaviour
{
    [SerializeField] private KuuppaKartPauseMenu settingsMenu;
    private KuuppaKartControls controls;
    private bool startRequested;

    private void Awake()
    {
        controls = GetComponent<KuuppaKartControls>();
        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();
    }

    private void OnEnable()
    {
        startRequested = false;
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name != "StartScreen")
            return;

        if (settingsMenu != null && settingsMenu.IsOpen)
            return;
        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();
        if (controls != null && controls.StartPressed)
            StartGame();
    }

    public void OpenVideoSettings()
    {
        if (SceneManager.GetActiveScene().name == "StartScreen" && settingsMenu != null)
            settingsMenu.OpenSettingsFromStartScreen();
    }

    public void OpenControlsSettings()
    {
        if (SceneManager.GetActiveScene().name == "StartScreen" && settingsMenu != null)
            settingsMenu.OpenControlsFromStartScreen();
    }

    public void OpenGameplaySettings()
    {
        if (SceneManager.GetActiveScene().name == "StartScreen" && settingsMenu != null)
            settingsMenu.OpenGameplaySettingsFromStartScreen();
    }

    public void OpenSettings()
    {
        OpenVideoSettings();
    }

    public void StartGame()
    {
        if (startRequested || SceneManager.GetActiveScene().name != "StartScreen" || SceneTransitionManager.IsTransitioning || (settingsMenu != null && settingsMenu.IsOpen))
            return;
        if (!Application.CanStreamedLevelBeLoaded("DifficultySelect"))
        {
            Debug.LogError("StartMenuManager: DifficultySelect is not included in Build Settings.");
            return;
        }
        startRequested = true;
        SceneTransitionManager.LoadScene("DifficultySelect");
    }
}