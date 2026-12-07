using UnityEngine;
using UnityEngine.SceneManagement;

public class StartMenuManager : MonoBehaviour
{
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

        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();
        if (controls != null && controls.StartPressed)
            StartGame();
    }

    public void StartGame()
    {
        if (startRequested || SceneManager.GetActiveScene().name != "StartScreen" || SceneTransitionManager.IsTransitioning)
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