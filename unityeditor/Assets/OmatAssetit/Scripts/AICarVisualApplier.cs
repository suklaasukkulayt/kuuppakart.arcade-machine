using UnityEngine;

public class AICarVisualApplier : MonoBehaviour
{
    [SerializeField] private Transform visualMount;
    [SerializeField] private GameObject originalVisualRoot;
    [SerializeField] private Vector3 colliderPadding = new Vector3(0.08f, 0.05f, 0.12f);
    private GameObject activeVisual;

    public void Initialize(CarDatabase database, CarDefinition car, Color requestedColor, string requestedColorName)
    {
        if (database == null || car == null || car.visualPrefab == null)
            return;

        if (visualMount == null)
            visualMount = transform;

        HideOriginalVisual();
        if (activeVisual != null)
            Destroy(activeVisual);

        activeVisual = Instantiate(car.visualPrefab, visualMount, false);
        activeVisual.name = car.displayName + " AI Model";
        activeVisual.transform.localPosition = car.visualLocalPosition;
        activeVisual.transform.localRotation = Quaternion.Euler(car.visualLocalEulerAngles);
        activeVisual.transform.localScale = car.visualLocalScale * database.GetVisualScaleMultiplier(car);
        MakeVisualOnly(activeVisual);

        bool isBasic = car.StableId == "basic";
        if (isBasic)
            CarColorUtility.Apply(activeVisual, requestedColor);

        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null)
            body.mass = car.rigidbodyMass;

        AICar ai = GetComponent<AICar>();
        if (ai != null && !isBasic)
        {
            ai.speed = car.topSpeed;
            ai.acceleration = car.acceleration;
            ai.driftMinSpeed = car.driftMinSpeed;
            ai.driftSteerThreshold = car.driftTurnThreshold;
            ai.driftYawMultiplier = car.driftYawMultiplier;
            ai.driftLateralAcceleration = car.driftLateralAcceleration;
            ai.driftLateralSpeed = car.driftLateralSpeed;
            ai.driftRecoveryGrip = car.driftRecoveryGrip;
        }

        if (ai != null && car.wheelieInsteadOfDrift)
            ai.enableDrifting = false;

        Color mapColor = isBasic ? requestedColor : CarColorUtility.GetMinimapColor(activeVisual, car, requestedColor);
        string colorName = isBasic ? requestedColorName : CarColorUtility.GetClosestName(mapColor);
        CarAIInfo info = GetComponent<CarAIInfo>();
        if (info == null)
            info = gameObject.AddComponent<CarAIInfo>();
        info.carDefinition = car;
        info.carColor = mapColor;
        info.colorName = colorName;
        info.isBasicCar = isBasic;

        if (TryGetLocalBounds(activeVisual.transform, out Bounds bounds))
        {
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null)
            {
                Vector3 size = bounds.size + Vector3.Max(Vector3.zero, colliderPadding);
                box.center = bounds.center;
                box.size = new Vector3(Mathf.Max(0.05f, size.x), Mathf.Max(0.05f, size.y), Mathf.Max(0.05f, size.z));
            }

            AICarEffects effects = GetComponent<AICarEffects>();
            if (effects == null)
                effects = gameObject.AddComponent<AICarEffects>();
            effects.Initialize(ai, bounds);
        }
    }

    private void HideOriginalVisual()
    {
        Transform root = originalVisualRoot != null ? originalVisualRoot.transform : transform;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (activeVisual != null && renderers[i].transform.IsChildOf(activeVisual.transform))
                continue;
            if (renderers[i] is ParticleSystemRenderer || renderers[i] is TrailRenderer || renderers[i] is LineRenderer)
                continue;
            renderers[i].enabled = false;
        }
    }

    private bool TryGetLocalBounds(Transform root, out Bounds bounds)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bounds = new Bounds();
        bool found = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
                continue;
            Bounds local = renderer.localBounds;
            if (local.size.sqrMagnitude < 0.00001f)
                continue;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = new Vector3(
                    (corner & 1) == 0 ? local.min.x : local.max.x,
                    (corner & 2) == 0 ? local.min.y : local.max.y,
                    (corner & 4) == 0 ? local.min.z : local.max.z
                );
                point = transform.InverseTransformPoint(renderer.transform.TransformPoint(point));
                if (!found)
                {
                    bounds = new Bounds(point, Vector3.zero);
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(point);
                }
            }
        }
        return found;
    }

    private void MakeVisualOnly(GameObject carObject)
    {
        Collider[] colliders = carObject.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = false;
        Rigidbody[] bodies = carObject.GetComponentsInChildren<Rigidbody>(true);
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i].isKinematic = true;
            bodies[i].detectCollisions = false;
        }
        MonoBehaviour[] scripts = carObject.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < scripts.Length; i++)
            scripts[i].enabled = false;
        Camera[] cameras = carObject.GetComponentsInChildren<Camera>(true);
        for (int i = 0; i < cameras.Length; i++)
            cameras[i].enabled = false;
        AudioListener[] listeners = carObject.GetComponentsInChildren<AudioListener>(true);
        for (int i = 0; i < listeners.Length; i++)
            listeners[i].enabled = false;
    }
}