using System;
using UnityEngine;

public static class KuuppaKartAudioSettings
{
    private const string MusicKey = "KuuppaKart_Audio_Music";
    private const string SfxKey = "KuuppaKart_Audio_Sfx";
    private const string ProfileName = "EngineSoundProfile";
    private static float music = -1f;
    private static float sfx = -1f;
    public static event Action Changed;
    public static bool SfxPreview;
    public static float SfxPreviewUntil;
    public static bool SfxPreviewActive => SfxPreview || Time.unscaledTime < SfxPreviewUntil;

    public static float MusicVolume
    {
        get
        {
            if (music < 0f)
                music = Load(MusicKey, true);
            return music;
        }
    }

    public static float SfxVolume
    {
        get
        {
            if (sfx < 0f)
                sfx = Load(SfxKey, false);
            return sfx;
        }
    }

    public static void SetMusicVolume(float value)
    {
        music = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicKey, music);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void SetSfxVolume(float value)
    {
        sfx = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxKey, sfx);
        PlayerPrefs.Save();
        SfxPreviewUntil = Time.unscaledTime + 0.8f;
        Changed?.Invoke();
    }

    private static float Load(string key, bool isMusic)
    {
        if (PlayerPrefs.HasKey(key))
            return Mathf.Clamp01(PlayerPrefs.GetFloat(key, 1f));

        EngineSoundProfile profile = Resources.Load<EngineSoundProfile>(ProfileName);
        if (profile == null)
            return 1f;
        return Mathf.Clamp01(isMusic ? profile.defaultMusicVolume : profile.defaultSfxVolume);
    }
}