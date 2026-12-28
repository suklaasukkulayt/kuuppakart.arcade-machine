using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(ParticleSystem))]
public sealed class ChristmasSnowfall : MonoBehaviour
{
    [SerializeField] private Transform cameraTarget;
    [SerializeField] private float cameraHeight = 8f;

    private ParticleSystem snow;
    private Texture2D flakeTexture;
    private Material flakeMaterial;
    private float nextCameraLookup;

    private void Awake()
    {
        snow = GetComponent<ParticleSystem>();
        Configure();
    }

    private void OnEnable()
    {
        if (snow != null)
            snow.Play(true);
    }

    private void OnDisable()
    {
        if (snow != null)
            snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void LateUpdate()
    {
        if (cameraTarget == null && Time.unscaledTime >= nextCameraLookup)
        {
            nextCameraLookup = Time.unscaledTime + 1f;
            FindPlayerCamera();
        }

        if (cameraTarget == null)
            return;

        transform.position = cameraTarget.position + Vector3.up * cameraHeight;
        transform.rotation = Quaternion.identity;
    }

    private void FindPlayerCamera()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
            return;

        Camera playerCamera = player.GetComponentInChildren<Camera>(true);

        if (playerCamera != null)
            cameraTarget = playerCamera.transform;
    }

    private void Configure()
    {
        var main = snow.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 270;
        main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 9f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
        main.startColor = Color.white;
        main.gravityModifier = 0f;
        var emission = snow.emission;
        emission.rateOverTime = 30f;
        var shape = snow.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(50f, 20f, 50f);
        var velocity = snow.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        velocity.y = new ParticleSystem.MinMaxCurve(-1.5f, -0.8f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);

        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.9f, 0.15f),
                new GradientAlphaKey(0.9f, 0.85f),
                new GradientAlphaKey(0f, 1f)
            }
        );

        var color = snow.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(gradient);
        var collision = snow.collision;
        collision.enabled = false;
        var trails = snow.trails;
        trails.enabled = false;
        var renderer = snow.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.alignment = ParticleSystemRenderSpace.View;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        flakeMaterial = CreateSnowMaterial();
        if (flakeMaterial != null)
            renderer.sharedMaterial = flakeMaterial;
    }

    private Material CreateSnowMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        if (shader == null)
        {
            Debug.LogError("ChristmasSnowfall: URP Particles Unlit shader missing.");
            return null;
        }

        flakeTexture = new Texture2D(16, 16, TextureFormat.RGBA32, false, true);
        flakeTexture.name = "Runtime Snowflake";
        flakeTexture.wrapMode = TextureWrapMode.Clamp;
        flakeTexture.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[256];

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                float dx = (x + 0.5f) / 8f - 1f;
                float dy = (y + 0.5f) / 8f - 1f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                float a = 1f - Mathf.InverseLerp(0.55f, 1f, distance);
                a = a * a * (3f - 2f * a);

                pixels[y * 16 + x] = new Color(1f, 1f, 1f, a);
            }
        }

        flakeTexture.SetPixels(pixels);
        flakeTexture.Apply(false, true);
        Material material = new Material(shader);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        if (material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", flakeTexture);

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", Color.white);

        return material;
    }

    private void OnDestroy()
    {
        if (flakeMaterial != null)
            Destroy(flakeMaterial);

        if (flakeTexture != null)
            Destroy(flakeTexture);
    }
}