using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(500)]
public class KuuppaKartCulling : MonoBehaviour
{
    private sealed class Npc
    {
        public Animator animator;
        public SkinnedMeshRenderer[] renderers;
    }

    private sealed class Prop
    {
        public readonly List<Renderer> renderers = new List<Renderer>();
        public Bounds bounds;
        public bool hasBounds;
        public bool moving;
        public bool hidden;
    }

    [Header("Camera")]
    public Camera targetCamera;

    [Header("Effects")]
    [Min(10f)] public float effectsMaxDistance = 70f;
    [Min(0f)] public float alwaysActiveRadius = 18f;
    [Min(0f)] public float frustumMargin = 4f;
    [Min(0.05f)] public float updateInterval = 0.25f;
    [Min(10f)] public float rescanInterval = 60f;

    [Header("NPC animations")]
    [Min(10f)] public float animatorMaxDistance = 70f;
    [Min(0f)] public float animatorMargin = 1f;

    [Header("Props (layer)")]
    public string propLayerName = "Props";
    [Min(10f)] public float smallPropDistance = 70f;
    [Min(10f)] public float bigPropDistance = 100f;
    [Min(0.5f)] public float smallPropMaxSize = 0.65f;
    [Min(0f)] public float propHysteresis = 3f;
    [Min(10)] public int propsPerFrame = 250;

    [Header("Level of detail by resolution")]
    [Min(240f)] public float referenceHeight = 1080f;
    [Range(0.1f, 1f)] public float minimumDetail = 0.4f;

    private readonly List<AICarEffects> effects = new List<AICarEffects>();
    private readonly List<Npc> npcs = new List<Npc>();
    private readonly List<Prop> props = new List<Prop>();
    private readonly Plane[] planes = new Plane[6];
    private Camera followUnityCamera;
    private float nextUpdateTime;
    private float nextRescanTime;
    private float npcCullStartTime;
    private float secondScanTime;
    private bool secondScanDone;
    private int propCursor;
    private float baseLodBias;
    private float appliedLodBias = -1f;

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
        LookBackCamera followCamera = FindFirstObjectByType<LookBackCamera>();
        if (followCamera != null && followCamera.carCamera != null)
            followUnityCamera = followCamera.carCamera.GetComponent<Camera>();
        npcCullStartTime = Time.time + 0.5f;
        secondScanTime = Time.time + 2f;
        RescanEffects();
        CollectNpcs();
        CollectProps();
        ApplyTerrainLimits();
    }

    private void LateUpdate()
    {
        Camera cam = GetCamera();
        if (cam == null)
            return;

        if (!secondScanDone && Time.time >= secondScanTime)
        {
            secondScanDone = true;
            RescanEffects();
            CollectNpcs();
            CollectProps();
        }

        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        Vector3 camPosition = cam.transform.position;

        UpdateNpcs(camPosition);
        UpdateProps(camPosition, propsPerFrame);
        UpdateDetail(cam);

        if (Time.time < nextUpdateTime)
            return;
        nextUpdateTime = Time.time + updateInterval;
        if (Time.time >= nextRescanTime)
            RescanEffects();
        UpdateEffects(camPosition);
    }

    private Camera GetCamera()
    {
        if (targetCamera != null && targetCamera.isActiveAndEnabled)
            return targetCamera;
        if (followUnityCamera != null && followUnityCamera.isActiveAndEnabled)
            return followUnityCamera;
        return Camera.main;
    }

    private void ApplyTerrainLimits()
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            terrain.treeDistance = Mathf.Min(terrain.treeDistance, 300f);
            terrain.detailObjectDistance = Mathf.Min(terrain.detailObjectDistance, 60f);
            terrain.heightmapPixelError = Mathf.Max(terrain.heightmapPixelError, 8f);
        }
    }

    private void RescanEffects()
    {
        nextRescanTime = Time.time + rescanInterval;
        effects.Clear();
        effects.AddRange(FindObjectsByType<AICarEffects>(FindObjectsSortMode.None));
    }

    private void CollectNpcs()
    {
        RestoreNpcs();
        npcs.Clear();
        Animator[] found = FindObjectsByType<Animator>(FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
        {
            Animator animator = found[i];
            if (animator == null || animator.GetComponentInParent<Player>() != null || animator.GetComponentInParent<Canvas>() != null)
                continue;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            SkinnedMeshRenderer[] renderers = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool pedestrian = animator.GetComponentInParent<PedestrianWalker>() != null || animator.GetComponentInParent<CityPeople.CityPeople>() != null;
            bool character = renderers.Length > 0 && animator.GetComponentInParent<CarIdentify>() == null;
            if (!pedestrian && !character)
                continue;
            for (int r = 0; r < renderers.Length; r++)
                renderers[r].updateWhenOffscreen = false;
            npcs.Add(new Npc { animator = animator, renderers = renderers });
        }
    }

    private void UpdateNpcs(Vector3 camPosition)
    {
        if (Time.time < npcCullStartTime)
            return;

        float maxSqr = animatorMaxDistance * animatorMaxDistance;
        for (int i = npcs.Count - 1; i >= 0; i--)
        {
            Npc npc = npcs[i];
            if (npc.animator == null)
            {
                npcs.RemoveAt(i);
                continue;
            }

            Vector3 position = npc.animator.transform.position;
            bool visible = (position - camPosition).sqrMagnitude <= maxSqr;
            if (visible)
            {
                Bounds bounds = new Bounds(position + Vector3.up, new Vector3(1f, 2f, 1f));
                for (int r = 0; r < npc.renderers.Length; r++)
                    if (npc.renderers[r] != null)
                        bounds.Encapsulate(npc.renderers[r].bounds);
                bounds.Expand(animatorMargin * 2f);
                visible = GeometryUtility.TestPlanesAABB(planes, bounds);
            }

            if (npc.animator.enabled != visible)
                npc.animator.enabled = visible;
        }
    }

    private void CollectProps()
    {
        RestoreProps();
        props.Clear();
        propCursor = 0;
        int layer = string.IsNullOrEmpty(propLayerName) ? -1 : LayerMask.NameToLayer(propLayerName);
        if (layer < 0)
            return;

        Dictionary<Transform, Prop> lookup = new Dictionary<Transform, Prop>();
        Renderer[] found = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
        {
            Renderer item = found[i];
            if (item.gameObject.layer != layer || !(item is MeshRenderer || item is SkinnedMeshRenderer))
                continue;
            if (item.GetComponentInParent<Player>(true) != null || item.GetComponentInParent<CarIdentify>(true) != null)
                continue;

            Transform owner = item.transform;
            while (owner.parent != null && owner.parent.gameObject.layer == layer && (owner.parent.GetComponent<Renderer>() != null || owner.parent.GetComponent<LODGroup>() != null))
                owner = owner.parent;

            if (!lookup.TryGetValue(owner, out Prop prop))
            {
                prop = new Prop();
                prop.moving = owner.GetComponentInParent<Rigidbody>(true) != null || owner.GetComponentInParent<Animator>(true) != null;
                lookup.Add(owner, prop);
                props.Add(prop);
            }
            prop.renderers.Add(item);
        }

        Camera cam = GetCamera();
        if (cam != null)
            UpdateProps(cam.transform.position, props.Count);
    }

    private void UpdateProps(Vector3 camPosition, int budget)
    {
        int count = Mathf.Min(budget, props.Count);
        for (int i = 0; i < count; i++)
        {
            if (propCursor >= props.Count)
                propCursor = 0;
            EvaluateProp(props[propCursor++], camPosition);
        }
    }

    private void EvaluateProp(Prop prop, Vector3 camPosition)
    {
        if (!prop.hasBounds || prop.moving)
            UpdateBounds(prop);
        if (!prop.hasBounds)
            return;

        Vector3 size = prop.bounds.size;
        float limit = Mathf.Max(size.x, size.y, size.z) <= smallPropMaxSize ? smallPropDistance : bigPropDistance;
        if (prop.hidden)
            limit -= propHysteresis;
        bool hide = prop.bounds.SqrDistance(camPosition) > limit * limit;
        if (hide != prop.hidden)
            SetPropHidden(prop, hide);
    }

    private static void UpdateBounds(Prop prop)
    {
        prop.hasBounds = false;
        for (int i = 0; i < prop.renderers.Count; i++)
        {
            Renderer item = prop.renderers[i];
            if (item == null || !item.gameObject.activeInHierarchy)
                continue;
            if (!prop.hasBounds)
            {
                prop.bounds = item.bounds;
                prop.hasBounds = true;
            }
            else
            {
                prop.bounds.Encapsulate(item.bounds);
            }
        }
    }

    private static void SetPropHidden(Prop prop, bool hidden)
    {
        prop.hidden = hidden;
        for (int i = 0; i < prop.renderers.Count; i++)
            if (prop.renderers[i] != null)
                prop.renderers[i].forceRenderingOff = hidden;
    }

    private void UpdateDetail(Camera cam)
    {
        float height = cam.pixelHeight;
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
            height *= urp.renderScale;

        if (!Mathf.Approximately(QualitySettings.lodBias, appliedLodBias))
            baseLodBias = QualitySettings.lodBias;
        appliedLodBias = baseLodBias * Mathf.Clamp(height / referenceHeight, minimumDetail, 1f);
        if (!Mathf.Approximately(QualitySettings.lodBias, appliedLodBias))
            QualitySettings.lodBias = appliedLodBias;
    }

    private void UpdateEffects(Vector3 camPosition)
    {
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

    private void RestoreNpcs()
    {
        for (int i = 0; i < npcs.Count; i++)
            if (npcs[i].animator != null)
                npcs[i].animator.enabled = true;
    }

    private void RestoreProps()
    {
        for (int i = 0; i < props.Count; i++)
            if (props[i].hidden)
                SetPropHidden(props[i], false);
    }

    private void OnDestroy()
    {
        RestoreNpcs();
        RestoreProps();
        if (appliedLodBias >= 0f && Mathf.Approximately(QualitySettings.lodBias, appliedLodBias))
            QualitySettings.lodBias = baseLodBias;
    }
}