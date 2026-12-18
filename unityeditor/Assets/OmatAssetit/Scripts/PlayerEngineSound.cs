using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Player))]
public class PlayerEngineSound : MonoBehaviour
{
    private Player player;
    private KuuppaKartControls controls;
    private EngineSoundProfile profile;
    private EngineSoundProfile overrideProfile;
    private EngineSoundProfile.Layer[] layers;
    private AudioSource[] onSources;
    private AudioSource[] offSources;
    private AudioSource driftSource;
    private float carPitch = 1f;
    private float carVolume = 1f;
    private float rpm;
    private float load;
    private float airTime;
    private float shiftTimer;
    private float driftLevel;
    private int gear;

    public void SetCar(float pitch, float volume, EngineSoundProfile engineProfile)
    {
        carPitch = Mathf.Max(0.1f, pitch);
        carVolume = Mathf.Clamp01(volume);
        overrideProfile = engineProfile;
    }

    public bool Owns(AudioSource source)
    {
        if (source == null)
            return false;
        if (source == driftSource)
            return true;
        if (onSources == null)
            return false;
        for (int i = 0; i < onSources.Length; i++)
        {
            if (onSources[i] == source || offSources[i] == source)
                return true;
        }

        return false;
    }

    private void Start()
    {
        player = GetComponent<Player>();
        controls = KuuppaKartControls.EnsureInstance();
        profile = overrideProfile != null ? overrideProfile : Resources.Load<EngineSoundProfile>("EngineSoundProfile");

        List<EngineSoundProfile.Layer> list = new List<EngineSoundProfile.Layer>();
        if (profile != null && profile.layers != null)
        {
            for (int i = 0; i < profile.layers.Length; i++)
            {
                if (profile.layers[i] != null && profile.layers[i].onThrottle != null)
                    list.Add(profile.layers[i]);
            }
        }

        if (profile == null || (list.Count == 0 && profile.driftLoop == null))
        {
            Debug.LogWarning("PlayerEngineSound: no sounds. Create Assets/Resources/EngineSoundProfile (Create > KuuppaKart > Engine Sound Profile) and assign clips.", this);
            enabled = false;
            return;
        }

        list.Sort((a, b) => a.rpm.CompareTo(b.rpm));
        layers = list.ToArray();
        onSources = new AudioSource[layers.Length];
        offSources = new AudioSource[layers.Length];
        for (int i = 0; i < layers.Length; i++)
        {
            onSources[i] = CreateSource(layers[i].onThrottle);
            offSources[i] = layers[i].offThrottle != null ? CreateSource(layers[i].offThrottle) : null;
        }

        if (profile.driftLoop != null)
            driftSource = CreateSource(profile.driftLoop);

        rpm = profile.idleRpm;
    }

    private AudioSource CreateSource(AudioClip clip)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.volume = 0f;
        source.time = Random.value * clip.length * 0.95f;
        source.Play();
        return source;
    }

    private void Update()
    {
        if (profile == null || layers == null)
            return;

        if (Time.timeScale <= 0f)
        {
            UpdatePaused();
            return;
        }

        float dt = Time.deltaTime;
        RacePhase phase = GameManager.Instance != null ? GameManager.Instance.Phase : RacePhase.Countdown;
        float speed = player.ForwardSpeed;
        float speed01 = Mathf.Abs(speed) / Mathf.Max(0.1f, player.BaseSpeed);

        if (layers.Length > 0)
        {
            float input = controls != null && phase != RacePhase.Finished ? controls.MoveVertical : 0f;
            float throttle = 0f;
            if (input > 0.1f && speed > -0.5f)
                throttle = Mathf.Clamp01(input);
            else if (input < -0.1f && speed < 0.1f && phase == RacePhase.Racing)
                throttle = Mathf.Clamp01(-input);
            if (player.IsBoosted)
                throttle = 1f;

            airTime = phase == RacePhase.Racing && !player.IsGrounded ? airTime + dt : 0f;
            bool freeRevving = phase != RacePhase.Racing || airTime > 0.15f;
            float rpm01 = freeRevving ? throttle * 0.9f : DrivingRpm01(speed01, throttle);
            float targetRpm = Mathf.Lerp(profile.idleRpm, profile.maxRpm, rpm01);

            float rate = targetRpm > rpm ? profile.rpmRiseSpeed : profile.rpmFallSpeed;
            rpm = Mathf.MoveTowards(rpm, targetRpm, rate * dt);
            shiftTimer = Mathf.Max(0f, shiftTimer - dt);
            float targetLoad = shiftTimer > 0f ? 0.05f : throttle;
            load = Mathf.MoveTowards(load, targetLoad, 6f * dt);
            ApplyToSources(1f);
        }

        UpdateDrift(dt, phase == RacePhase.Racing, speed01);
    }

    private void UpdatePaused()
    {
        float dt = Time.unscaledDeltaTime;
        bool preview = KuuppaKartAudioSettings.SfxPreviewActive;
        if (layers.Length > 0)
        {
            float targetRpm = preview ? Mathf.Lerp(profile.idleRpm, profile.maxRpm, 0.35f) : profile.idleRpm;
            rpm = Mathf.MoveTowards(rpm, targetRpm, profile.rpmRiseSpeed * dt);
            load = Mathf.MoveTowards(load, preview ? 0.6f : 0f, 6f * dt);
            ApplyToSources(preview ? 1f : 0f);
        }

        if (driftSource != null)
            driftSource.volume = 0f;
    }

    private void UpdateDrift(float dt, bool racing, float speed01)
    {
        if (driftSource == null)
            return;

        bool drifting = racing && player.IsDrifting && speed01 > 0.15f && (!profile.driftNeedsGround || player.IsGrounded);
        float fadeTime = drifting ? profile.driftFadeInTime : profile.driftFadeOutTime;
        driftLevel = Mathf.MoveTowards(driftLevel, drifting ? 1f : 0f, dt / Mathf.Max(0.01f, fadeTime));
        float speedFactor = Mathf.Clamp01(speed01);
        driftSource.pitch = Mathf.Lerp(profile.driftMinPitch, profile.driftMaxPitch, speedFactor);
        driftSource.volume = profile.driftVolume * KuuppaKartAudioSettings.SfxVolume * driftLevel * Mathf.Lerp(0.6f, 1f, speedFactor);
    }

    private float DrivingRpm01(float speed01, float throttle)
    {
        int gearCount = profile.gearCount;
        float gearPosition = speed01 * gearCount;
        if (gearPosition > gear + 1f && gear < gearCount - 1)
        {
            gear++;
            shiftTimer = 0.14f;
        }
        else if (gearPosition < gear - 0.12f && gear > 0)
        {
            gear--;
        }

        float inGear = Mathf.Clamp(gearPosition - gear, 0f, 1.4f);
        float bottom = gear == 0 ? 0f : 0.4f;
        float top = gearCount > 1 ? Mathf.Lerp(0.72f, 0.92f, gear / (gearCount - 1f)) : 0.92f;
        float result = Mathf.LerpUnclamped(bottom, top, inGear);
        float clutchSlip = 1f - Mathf.Clamp01(speed01 * 8f);
        result = Mathf.Max(result, throttle * 0.55f * clutchSlip);
        if (player.IsBoosted)
            result += 0.08f;
        if (player.IsDrifting || player.IsWheelieing)
            result += 0.06f;
        return Mathf.Clamp01(result);
    }

    private void ApplyToSources(float gain)
    {
        float loadBlend = load * Mathf.PI * 0.5f;
        float baseVolume = profile.volume * carVolume * KuuppaKartAudioSettings.SfxVolume * gain;
        for (int i = 0; i < layers.Length; i++)
        {
            float weight = LayerWeight(i);
            float pitch = Mathf.Clamp(rpm / Mathf.Max(1f, layers[i].rpm), profile.minPitch, profile.maxPitch) * carPitch;
            float onGain = offSources[i] != null ? Mathf.Sin(loadBlend) : Mathf.Lerp(profile.coastVolume, 1f, load);
            SetSource(onSources[i], pitch, baseVolume * weight * onGain);
            SetSource(offSources[i], pitch, baseVolume * weight * Mathf.Cos(loadBlend));
        }
    }

    private float LayerWeight(int index)
    {
        int count = layers.Length;
        if (count == 1)
            return 1f;

        float current = layers[index].rpm;
        if (index == 0 && rpm <= current)
            return 1f;
        if (index == count - 1 && rpm >= current)
            return 1f;

        if (rpm < current)
        {
            float previous = layers[index - 1].rpm;
            if (rpm <= previous)
                return 0f;
            return Mathf.Sin(Mathf.InverseLerp(previous, current, rpm) * Mathf.PI * 0.5f);
        }

        float next = layers[index + 1].rpm;
        if (rpm >= next)
            return 0f;
        return Mathf.Cos(Mathf.InverseLerp(current, next, rpm) * Mathf.PI * 0.5f);
    }

    private void SetSource(AudioSource source, float pitch, float volume)
    {
        if (source == null)
            return;
        source.pitch = pitch;
        source.volume = volume;
    }
}