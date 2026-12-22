using UnityEngine;
using TMPro;
using System.Collections;

[DefaultExecutionOrder(1000)]
public class Countdown : MonoBehaviour
{
    public TMP_Text uiText;
    public int countdownFrom = 3;
    public float stepSeconds = 1f;

    private AudioSource sfxSource;

    IEnumerator Start()
    {
        AudioClip readyClip = Resources.Load<AudioClip>("PreRaceCountdownGetReadySFX");
        AudioClip goClip = Resources.Load<AudioClip>("PreRaceCountdownGoSFX");
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.volume = KuuppaKartAudioSettings.SfxVolume;

        for (int i = countdownFrom; i > 0; i--)
        {
            uiText.text = i.ToString();
            PlaySfx(readyClip);
            yield return new WaitForSeconds(stepSeconds);
        }

        uiText.text = "GO!";
        PlaySfx(goClip);
        yield return new WaitForSeconds(0.5f);
        uiText.text = "";
        GameManager.Instance.Phase = RacePhase.Racing;
    }

    private void LateUpdate()
    {
        if (sfxSource != null)
            sfxSource.volume = KuuppaKartAudioSettings.SfxVolume;
    }

    private void PlaySfx(AudioClip clip)
    {
        if (clip != null)
            sfxSource.PlayOneShot(clip);
    }
}