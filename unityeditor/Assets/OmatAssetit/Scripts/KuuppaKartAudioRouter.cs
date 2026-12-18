using System.Collections.Generic;
using UnityEngine;

public sealed class KuuppaKartAudioRouter : MonoBehaviour
{
    private sealed class Tracked
    {
        public float baseVolume;
        public float applied;
        public bool music;
    }

    private const float MusicClipSeconds = 30f;
    private const float ScanInterval = 0.5f;

    private static KuuppaKartAudioRouter instance;

    private readonly Dictionary<AudioSource, Tracked> tracked = new Dictionary<AudioSource, Tracked>();
    private readonly List<AudioSource> removeList = new List<AudioSource>();
    private float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null)
            return;

        GameObject routerObject = new GameObject("KuuppaKartAudioRouter");
        DontDestroyOnLoad(routerObject);
        instance = routerObject.AddComponent<KuuppaKartAudioRouter>();
    }

    private void OnEnable()
    {
        KuuppaKartAudioSettings.Changed += OnSettingsChanged;
    }

    private void OnDisable()
    {
        KuuppaKartAudioSettings.Changed -= OnSettingsChanged;
    }

    private void OnSettingsChanged()
    {
        Scan();
        int musicCount = 0;
        int sfxCount = 0;
        foreach (KeyValuePair<AudioSource, Tracked> pair in tracked)
        {
            if (pair.Key == null)
                continue;
            if (pair.Value.music)
                musicCount++;
            else
                sfxCount++;
        }

        Debug.Log("KuuppaKartAudio: music " + Mathf.RoundToInt(KuuppaKartAudioSettings.MusicVolume * 100f) + "% (" + musicCount + " sources), sound effects " + Mathf.RoundToInt(KuuppaKartAudioSettings.SfxVolume * 100f) + "% (" + sfxCount + " sources + engine)");
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime >= nextScan)
            Scan();

        float musicFactor = KuuppaKartAudioSettings.MusicVolume;
        float sfxFactor = KuuppaKartAudioSettings.SfxVolume;
        removeList.Clear();
        foreach (KeyValuePair<AudioSource, Tracked> pair in tracked)
        {
            AudioSource source = pair.Key;
            if (source == null)
            {
                removeList.Add(source);
                continue;
            }

            Tracked item = pair.Value;
            if (Mathf.Abs(source.volume - item.applied) > 0.0005f)
                item.baseVolume = source.volume;
            item.applied = item.baseVolume * (item.music ? musicFactor : sfxFactor);
            source.volume = item.applied;
        }

        for (int i = 0; i < removeList.Count; i++)
            tracked.Remove(removeList[i]);
    }

    private void Scan()
    {
        nextScan = Time.unscaledTime + ScanInterval;
        AudioSource[] sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sources[i];
            if (source == null || tracked.ContainsKey(source))
                continue;

            PlayerEngineSound engine = source.GetComponent<PlayerEngineSound>();
            if (engine != null && engine.Owns(source))
                continue;

            bool isMusic = (MusicManager.Instance != null && source.gameObject == MusicManager.Instance.gameObject) || (source.clip != null && source.clip.length >= MusicClipSeconds);
            Tracked item = new Tracked();
            item.baseVolume = source.volume;
            item.applied = source.volume;
            item.music = isMusic;
            tracked.Add(source, item);
        }
    }
}