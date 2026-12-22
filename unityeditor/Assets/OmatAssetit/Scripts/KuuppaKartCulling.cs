using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class KuuppaKartCulling : MonoBehaviour
{
    [Header("Camera")]
    public Camera targetCamera;

    [Header("Distances")]
    [Min(10f)] public float effectsMaxDistance = 70f;
    [Min(10f)] public float animatorMaxDistance = 90f;
    [Min(0f)] public float alwaysActiveRadius = 18f;
    [Min(0f)] public float frustumMargin = 4f;

    [Header("Update")]
    [Min(0.05f)] public float updateInterval = 0.25f;
    [Min(10f)] public float rescanInterval = 60f;

    [Header("Prop layer distance culling (optional)")]
    public string propLayerName = "Props";
    [Min(10f)] public float propCullDistance = 120f;

    private readonly List<AICarEffects> effects = new List<AICarEffects>();
    private readonly List<Animator> animators = new List<Animator>();
    private readonly Plane[] planes = new Plane[6];
    private float nextUpdateTime;
    private float nextRescanTime;
    private Transform playerTransform;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureExists();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureExists();
    }

    private static void EnsureExists()
    {
        if (FindFirstObjectByType<Player>() == null || FindFirstObjectByType<KuuppaKartCulling>() != null)
            return;
        new GameObject("KuuppaKartCulling").AddComponent<KuuppaKartCulling>();
    }

    private void Start()
    {
        Rescan();
        ApplyPropLayerCulling();
        ApplyTerrainLimits();
    }

    private void ApplyPropLayerCulling()
    {
        if (string.IsNullOrEmpty(propLayerName))
            return;
        int layer = LayerMask.NameToLayer(propLayerName);
        Camera cam = GetCamera();
        if (layer < 0 || cam == null)
            return;
        float[] distances = cam.layerCullDistances;
        distances[layer] = propCullDistance;
        cam.layerCullDistances = distances;
        cam.layerCullSpherical = true;
    }

    private void ApplyTerrainLimits()
    {
        foreach (Terrain terrain in Terrain.activeTerrains) { terrain.treeDistance = Mathf.Min(terrain.treeDistance, 300f); terrain.detailObjectDistance = Mathf.Min(terrain.detailObjectDistance, 60f); terrain.heightmapPixelError = Mathf.Max(terrain.heightmapPixelError, 8f); }
    }

    private Camera GetCamera()
    {
        if (targetCamera != null && targetCamera.isActiveAndEnabled)
            return targetCamera;
        return Camera.main;
    }

    private void Rescan()
    {
        nextRescanTime = Time.time + rescanInterval;
        GameObject player = GameObject.FindWithTag("Player");
        playerTransform = player != null ? player.transform : null;
        effects.Clear();
        effects.AddRange(FindObjectsByType<AICarEffects>(FindObjectsSortMode.None));
        animators.Clear();
        Animator[] found = FindObjectsByType<Animator>(FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
        {
            Animator animator = found[i];
            if (animator == null || animator.GetComponentInParent<Player>() != null || animator.GetComponentInParent<Canvas>() != null)
                continue;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (animator.GetComponentInParent<PedestrianWalker>() != null || animator.GetComponentInParent<CityPeople.CityPeople>() != null)
                animators.Add(animator);
        }

        SkinnedMeshRenderer[] skinned = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
        for (int i = 0; i < skinned.Length; i++)
            skinned[i].updateWhenOffscreen = false;
    }

    private void Update()
    {
        if (Time.time < nextUpdateTime)
            return;
        nextUpdateTime = Time.time + updateInterval;
        if (Time.time >= nextRescanTime)
            Rescan();

        Camera cam = GetCamera();
        if (cam == null)
            return;

        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        Vector3 camPosition = cam.transform.position;

        for (int i = effects.Count - 1; i >= 0; i--)
        {
            AICarEffects item = effects[i];
            if (item == null)
            {
                effects.RemoveAt(i);
                continue;
            }
            bool relevant = IsRelevant(item.transform.position, camPosition, effectsMaxDistance, 3f);
            if (item.enabled != relevant)
                SetEffectsActive(item, relevant);
        }

        for (int i = animators.Count - 1; i >= 0; i--)
        {
            Animator animator = animators[i];
            if (animator == null)
            {
                animators.RemoveAt(i);
                continue;
            }
            bool relevant = IsRelevant(animator.transform.position, camPosition, animatorMaxDistance, 2f);
            if (animator.enabled != relevant)
                animator.enabled = relevant;
        }
    }

    private bool IsRelevant(Vector3 position, Vector3 camPosition, float maxDistance, float radius)
    {
        float distance = Vector3.Distance(position, camPosition);
        if (distance <= alwaysActiveRadius)
            return true;
        if (distance > maxDistance)
            return false;
        Bounds bounds = new Bounds(position, Vector3.one * (radius * 2f + frustumMargin * 2f));
        return GeometryUtility.TestPlanesAABB(planes, bounds);
    }

    private void SetEffectsActive(AICarEffects item, bool active)
    {
        item.enabled = active;
        TrailRenderer[] trails = item.GetComponentsInChildren<TrailRenderer>(true);
        for (int i = 0; i < trails.Length; i++)
        {
            if (!active)
                trails[i].Clear();
            trails[i].enabled = active;
        }
        if (active)
            return;
        ParticleSystem[] particles = item.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particles.Length; i++)
            particles[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}