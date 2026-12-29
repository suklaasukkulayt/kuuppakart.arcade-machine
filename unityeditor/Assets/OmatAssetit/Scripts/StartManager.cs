using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using UnityEngine.EventSystems;

public class StartMenuManager : MonoBehaviour
{
    [SerializeField] private KuuppaKartPauseMenu settingsMenu;
    [SerializeField] private GameObject helpPanel;
    [SerializeField] private TMP_Text helpText;
    [Header("April Fools")]
    [SerializeField] private GameObject aprilFoolsObject;

    private static StartMenuManager current;
    private KuuppaKartControls controls;
    private bool startRequested;

    private void Awake()
    {
        if (current != null && current != this)
            Destroy(current);
        current = this;

        controls = GetComponent<KuuppaKartControls>();
        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();

        if (aprilFoolsObject != null)
            aprilFoolsObject.SetActive(KuuppaKartSeasons.IsAprilFools);

        if (helpPanel != null)
        {
            helpPanel.SetActive(false);
            if (helpText == null)
                helpText = helpPanel.GetComponentInChildren<TMP_Text>(true);
        }
    }

    private void OnEnable()
    {
        startRequested = false;
    }

    private void OnDestroy()
    {
        if (current == this)
            current = null;
    }

    private IEnumerator Start()
    {
        if (SceneManager.GetActiveScene().name != "StartScreen")
            yield break;

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();

        if (controls != null)
            controls.ResetTransientInputState();

        yield return null;

        EventSystem[] systems = FindObjectsByType<EventSystem>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < systems.Length; i++)
        {
            EventSystem system = systems[i];

            if (system == null || system.gameObject.scene != gameObject.scene)
                continue;

            BaseInputModule inputModule = system.GetComponent<BaseInputModule>();

            system.enabled = false;

            if (inputModule != null)
                inputModule.enabled = false;

            if (inputModule != null)
                inputModule.enabled = true;

            system.enabled = true;
            system.sendNavigationEvents = true;
            system.SetSelectedGameObject(null);
        }

        Canvas.ForceUpdateCanvases();
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name != "StartScreen")
            return;

        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();

        if (helpPanel != null && helpPanel.activeSelf)
        {
            if (controls != null && controls.MenuBackPressed)
                CloseHelp();
            return;
        }

        if (settingsMenu != null && settingsMenu.IsOpen)
            return;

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

    public void OpenAudioSettings()
    {
        if (SceneManager.GetActiveScene().name == "StartScreen" && settingsMenu != null)
            settingsMenu.OpenAudioSettingsFromStartScreen();
    }

    public void OpenSettings()
    {
        OpenVideoSettings();
    }

    public void OpenHelp()
    {
        if (SceneManager.GetActiveScene().name != "StartScreen" || helpPanel == null)
            return;

        if (settingsMenu != null && settingsMenu.IsOpen)
            return;

        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();

        if (helpText != null)
            helpText.text = BuildHelpText();

        helpPanel.SetActive(true);
    }

    public void CloseHelp()
    {
        if (helpPanel != null)
            helpPanel.SetActive(false);
    }

    
    private string BuildHelpText()
    {
        if (controls == null)
            return "Controls unavailable.";

        bool controller = settingsMenu != null && settingsMenu.SelectedController;
        bool arcade = controls.Profile == KuuppaKartControlProfile.Arcade;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Profile: " + controls.Profile.ToString().ToUpperInvariant());
        sb.AppendLine();

        sb.AppendLine(controller ? "CONTROLLER" : "KEYBOARD");
        AddBinding(sb, "Accelerate", KuuppaKartAction.Accelerate, controller);
        AddBinding(sb, "Brake", KuuppaKartAction.Brake, controller);
        AddBinding(sb, "Turn left", KuuppaKartAction.TurnLeft, controller);
        AddBinding(sb, "Turn right", KuuppaKartAction.TurnRight, controller);
        AddBinding(sb, "Boost", KuuppaKartAction.Boost, controller);
        AddBinding(sb, "Drift / Wheelie", KuuppaKartAction.Drift, controller);
        AddBinding(sb, "Look back", KuuppaKartAction.LookBack, controller);
        AddBinding(sb, "Pause", KuuppaKartAction.Pause, controller);
        AddBinding(sb, "Reset car", KuuppaKartAction.Reset, controller);
        AddBinding(sb, "Start game", KuuppaKartAction.Start, controller);
        sb.AppendLine();
        sb.AppendLine("MENU");

        if (!arcade || controller)
        {
            AddBinding(sb, "Navigate up", KuuppaKartAction.MenuUp, controller);
            AddBinding(sb, "Navigate down", KuuppaKartAction.MenuDown, controller);
        }

        AddBinding(sb, "Navigate left", KuuppaKartAction.MenuLeft, controller);
        AddBinding(sb, "Navigate right", KuuppaKartAction.MenuRight, controller);
        AddBinding(sb, "Confirm", KuuppaKartAction.MenuConfirm, controller);
        AddBinding(sb, "Back", KuuppaKartAction.MenuBack, controller);

        return sb.ToString();
    }

    private void AddBinding(StringBuilder sb, string label, KuuppaKartAction action, bool controller)
    {
        sb.AppendLine(label + ": " + controls.GetBindingDisplayName(action, controller));
    }

    public void StartGame()
    {
        if (startRequested || SceneManager.GetActiveScene().name != "StartScreen" || SceneTransitionManager.IsTransitioning || (settingsMenu != null && settingsMenu.IsOpen) || (helpPanel != null && helpPanel.activeSelf))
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