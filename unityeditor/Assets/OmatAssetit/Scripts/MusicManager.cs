using UnityEngine;
using UnityEngine.SceneManagement;

public class MusicManager : MonoBehaviour
{
    public static MusicManager Instance;
    private static readonly string[] MenuScenes = { "StartScreen", "DifficultySelect", "CarSelect" };
    private AudioSource audioSource;

    private static bool IsMenuScene(string sceneName)
    {
        for (int i = 0; i < MenuScenes.Length; i++)
        {
            if (MenuScenes[i] == sceneName)
                return true;
        }

        return false;
    }

    void Awake()
    {
        if (Instance != null)
        {
            AudioSource duplicateSource = GetComponent<AudioSource>();
            if (duplicateSource != null)
            {
                duplicateSource.Stop();
                duplicateSource.enabled = false;
                Destroy(duplicateSource);
            }
            Destroy(this);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        audioSource = GetComponent<AudioSource>();
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (!IsMenuScene(SceneManager.GetActiveScene().name))
            audioSource.Stop();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsMenuScene(scene.name))
            audioSource.Stop();
        else if (!audioSource.isPlaying)
            audioSource.Play();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
}