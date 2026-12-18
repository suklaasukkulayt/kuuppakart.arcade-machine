using System;
using UnityEngine;

[CreateAssetMenu(fileName = "EngineSoundProfile", menuName = "KuuppaKart/Engine Sound Profile")]
public sealed class EngineSoundProfile : ScriptableObject
{
    [Serializable]
    public sealed class Layer
    {
        public AudioClip onThrottle;
        public AudioClip offThrottle;
        public float rpm = 3000f;
    }

    [Header("Recordings (any order, sorted by rpm automatically)")]
    public Layer[] layers;

    [Header("Volume")]
    [Range(0f, 1f)] public float volume = 0.8f;
    [Range(0f, 1f)] public float coastVolume = 0.45f;

    [Header("Simulated engine")]
    public float idleRpm = 1000f;
    public float maxRpm = 7000f;
    [Range(1, 6)] public int gearCount = 5;
    public float rpmRiseSpeed = 6000f;
    public float rpmFallSpeed = 3500f;

    [Header("Drift sound (optional, loop)")]
    public AudioClip driftLoop;
    [Range(0f, 1f)] public float driftVolume = 0.8f;
    public float driftFadeInTime = 0.15f;
    public float driftFadeOutTime = 0.25f;
    public float driftMinPitch = 0.9f;
    public float driftMaxPitch = 1.2f;
    public bool driftNeedsGround = true;

    [Header("Default levels in the Audio menu (used until the player changes them)")]
    [Range(0f, 1f)] public float defaultMusicVolume = 1f;
    [Range(0f, 1f)] public float defaultSfxVolume = 1f;

    [Header("Pitch limits")]
    public float minPitch = 0.6f;
    public float maxPitch = 1.8f;
}