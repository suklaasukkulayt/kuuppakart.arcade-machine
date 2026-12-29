using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public sealed class KuuppaKartGameplaySettings : MonoBehaviour
{
    [Serializable]
    public sealed class ThemeProfile
    {
        public string displayName = "Default";
        public GameObject root;
        public bool fogEnabled;
        public FogMode fogMode = FogMode.ExponentialSquared;
        public Color fogColor = new Color(0.55f, 0.62f, 0.68f, 1f);
        [Min(0.0001f)] public float fogDensity = 0.015f;
        public float fogStartDistance = 0f;
        public float fogEndDistance = 250f;
        [Header("Night")]
        public bool enableNight;

        [Header("Custom lighting")]
        public bool overrideLighting;
        public Light sun;
        public Color sunColor = Color.white;
        [Min(0f)] public float daySunIntensity = 1f;
        [Min(0f)] public float nightSunIntensity = 0.12f;
        public Color ambientSkyColor = new Color(0.45f, 0.5f, 0.58f, 1f);
        public Color ambientEquatorColor = new Color(0.25f, 0.28f, 0.32f, 1f);
        public Color ambientGroundColor = new Color(0.12f, 0.12f, 0.14f, 1f);
        [Min(0f)] public float dayAmbientIntensity = 1f;
        [Min(0f)] public float nightAmbientIntensity = 0.2f;
    }

    private const string NightKey = "KuuppaKart_Gameplay_Night";
    private const string TerrainKey = "KuuppaKart_Gameplay_RemoveTerrain";
    private const string LookBackKey = "KuuppaKart_Gameplay_DisableLookBackAnimation";
    private const string SeasonKey = "KuuppaKart_Gameplay_Season";
    private const string PencilModeKey = "KuuppaKart_Gameplay_PencilMode";
    private bool applySceneEffects;
    private static int lookBackCache = -1;
    private static bool lookBackAnimationDisabled { get { if (lookBackCache < 0) lookBackCache = PlayerPrefs.GetInt(LookBackKey, 0); return lookBackCache != 0; } set { lookBackCache = value ? 1 : 0; } }

    [Header("Scene references")]
    [SerializeField] private Terrain[] terrains;
    [SerializeField] private Light defaultSun;
    [SerializeField] private ThemeProfile[] themes = { new ThemeProfile() };

    [Header("Night skybox")]
    [SerializeField] private Material nightSkybox;

    [Header("Default night lighting")]
    [Range(0f, 1f)] [SerializeField] private float nightSunMultiplier = 0.15f;
    [Range(0f, 1f)] [SerializeField] private float nightAmbientMultiplier = 0.25f;

    private TerrainCollider[] terrainColliders;
    private bool[] terrainOriginalEnabled;
    private bool[] colliderOriginalEnabled;
    private bool defaultFogEnabled;
    private FogMode defaultFogMode;
    private Color defaultFogColor;
    private float defaultFogDensity;
    private float defaultFogStart;
    private float defaultFogEnd;
    private Material defaultSkybox;
    private GameplayFreecam freecam;
    private AmbientMode defaultAmbientMode;
    private Color defaultAmbientSky;
    private Color defaultAmbientEquator;
    private Color defaultAmbientGround;
    private Color defaultAmbientLight;
    private float defaultAmbientIntensity;
    private Light defaultRenderSun;
    private bool defaultSunEnabled;
    private Color defaultSunColor;
    private float defaultSunIntensity;
    private GameObject[] pencilRoots;
    public bool NightEnabled => PlayerPrefs.GetInt(NightKey, 0) != 0;
    public bool NightActive
    {
        get
        {
            ThemeProfile theme = themes != null && themes.Length > 0 ? themes[GetThemeIndex()] : null;
            return NightEnabled || (theme != null && theme.enableNight);
        }
    }
    public bool TerrainRemoved => PlayerPrefs.GetInt(TerrainKey, 0) != 0;
    public bool LookBackAnimationDisabled => lookBackAnimationDisabled;
    public bool FreecamEnabled => freecam != null && freecam.IsActive;
    public bool PencilModeEnabled => PlayerPrefs.GetInt(PencilModeKey, 0) != 0;
    private string SelectedSeason => PlayerPrefs.GetString(SeasonKey, KuuppaKartSeasons.Auto);

    public string CurrentThemeName
    {
        get
        {
            string selected = SelectedSeason;
            if (selected == KuuppaKartSeasons.Auto || !applySceneEffects)
                return selected;

            int index = GetThemeIndex();
            return index > 0 ? themes[index].displayName : KuuppaKartSeasons.Default;
        }
    }

    public static bool DisableLookBackTransition => lookBackAnimationDisabled;

    private void Awake()
    {
        applySceneEffects = GameManager.IsGameplayScene(SceneManager.GetActiveScene().name);
        if (!applySceneEffects)
            return;
        freecam = GetComponent<GameplayFreecam>();
        if (freecam == null)
            freecam = gameObject.AddComponent<GameplayFreecam>();
        defaultRenderSun = RenderSettings.sun;
        if (defaultSun == null)
            defaultSun = defaultRenderSun;
        if (defaultRenderSun == null)
            defaultRenderSun = defaultSun;

        CaptureSceneDefaults();
        CacheTerrainStates();
        CachePencilRoots();
        ApplyAll();
    }

    private void CaptureSceneDefaults()
    {
        defaultSkybox = RenderSettings.skybox;
        defaultFogEnabled = RenderSettings.fog;
        defaultFogMode = RenderSettings.fogMode;
        defaultFogColor = RenderSettings.fogColor;
        defaultFogDensity = RenderSettings.fogDensity;
        defaultFogStart = RenderSettings.fogStartDistance;
        defaultFogEnd = RenderSettings.fogEndDistance;
        defaultAmbientMode = RenderSettings.ambientMode;
        defaultAmbientSky = RenderSettings.ambientSkyColor;
        defaultAmbientEquator = RenderSettings.ambientEquatorColor;
        defaultAmbientGround = RenderSettings.ambientGroundColor;
        defaultAmbientLight = RenderSettings.ambientLight;
        defaultAmbientIntensity = RenderSettings.ambientIntensity;

        if (defaultSun != null)
        {
            defaultSunEnabled = defaultSun.enabled;
            defaultSunColor = defaultSun.color;
            defaultSunIntensity = defaultSun.intensity;
        }
    }

    private void CacheTerrainStates()
    {
        int count = terrains == null ? 0 : terrains.Length;
        terrainColliders = new TerrainCollider[count];
        terrainOriginalEnabled = new bool[count];
        colliderOriginalEnabled = new bool[count];

        for (int i = 0; i < count; i++)
        {
            Terrain terrain = terrains[i];
            if (terrain == null)
                continue;

            terrainOriginalEnabled[i] = terrain.enabled;
            terrainColliders[i] = terrain.GetComponent<TerrainCollider>();
            if (terrainColliders[i] != null)
                colliderOriginalEnabled[i] = terrainColliders[i].enabled;
        }
    }

    public void ToggleNight()
    {
        PlayerPrefs.SetInt(NightKey, NightEnabled ? 0 : 1);
        PlayerPrefs.Save();
        if (applySceneEffects)
            ApplyTheme();
    }

    public void ToggleTerrain()
    {
        PlayerPrefs.SetInt(TerrainKey, TerrainRemoved ? 0 : 1);
        PlayerPrefs.Save();
        if (applySceneEffects)
            ApplyTerrain();
    }

    public void ToggleLookBackAnimation()
    {
        lookBackAnimationDisabled = !lookBackAnimationDisabled;
        PlayerPrefs.SetInt(LookBackKey, lookBackAnimationDisabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void TogglePencilMode()
    {
        PlayerPrefs.SetInt(PencilModeKey, PencilModeEnabled ? 0 : 1);
        PlayerPrefs.Save();

        if (applySceneEffects)
            ApplyPencilMode();
    }

    public void ToggleFreecam()
    {
        if (freecam == null)
            freecam = GetComponent<GameplayFreecam>();
        if (freecam == null)
            freecam = gameObject.AddComponent<GameplayFreecam>();
        freecam.Toggle();
    }

    public void NextTheme()
    {
        List<string> options = new List<string> { KuuppaKartSeasons.Auto, KuuppaKartSeasons.Default };

        if (!applySceneEffects)
            options.AddRange(KuuppaKartSeasons.ThemeNames);
        else if (themes != null)
            for (int i = 1; i < themes.Length; i++)
                if (themes[i] != null && !string.IsNullOrWhiteSpace(themes[i].displayName))
                    options.Add(themes[i].displayName);

        int current = options.IndexOf(CurrentThemeName);
        PlayerPrefs.SetString(SeasonKey, options[(current + 1) % options.Count]);
        PlayerPrefs.Save();
        if (applySceneEffects)
            ApplyTheme();
    }

    private void ApplyAll()
    {
        ApplyTerrain();
        ApplyPencilMode();
        ApplyTheme();
    }

    private void ApplyTerrain()
    {
        if (terrains == null)
            return;

        for (int i = 0; i < terrains.Length; i++)
        {
            if (terrains[i] != null)
                terrains[i].enabled = TerrainRemoved ? false : terrainOriginalEnabled[i];
            if (terrainColliders != null && i < terrainColliders.Length && terrainColliders[i] != null)
                terrainColliders[i].enabled = TerrainRemoved ? false : colliderOriginalEnabled[i];
        }
    }

    private void CachePencilRoots()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        List<GameObject> roots = new List<GameObject>();

        foreach (GameObject sceneRoot in activeScene.GetRootGameObjects())
        {
            Transform[] transforms = sceneRoot.GetComponentsInChildren<Transform>(true);

            for (int i = 0; i < transforms.Length; i++)
            {
                Transform candidate = transforms[i];
                if (candidate.name == "Pencils" && candidate.GetComponentInChildren<LODGroup>(true) != null)
                {
                    roots.Add(candidate.gameObject);
                }
            }
        }
        pencilRoots = roots.ToArray();
    }

    private void ApplyPencilMode()
    {
        if (pencilRoots == null)
            CachePencilRoots();

        bool enabled = PencilModeEnabled;
        for (int i = 0; i < pencilRoots.Length; i++)
        {
            if (pencilRoots[i] != null)
                pencilRoots[i].SetActive(enabled);
        }
    }

    private void ApplyTheme()
    {
        int index = GetThemeIndex();
        ThemeProfile theme = themes != null && themes.Length > 0 ? themes[index] : null;
        bool nightActive = NightEnabled || (theme != null && theme.enableNight);
        RenderSettings.skybox = nightActive && nightSkybox != null ? nightSkybox : defaultSkybox;

        if (themes != null)
        {
            for (int i = 0; i < themes.Length; i++)
                if (themes[i] != null && themes[i].root != null)
                    themes[i].root.SetActive(i == index);
        }

        if (theme == null || index == 0)
            ApplyDefaultFog();
        else
        {
            RenderSettings.fog = theme.fogEnabled;
            RenderSettings.fogMode = theme.fogMode;
            RenderSettings.fogColor = theme.fogColor;
            RenderSettings.fogDensity = Mathf.Max(0.0001f, theme.fogDensity);
            RenderSettings.fogStartDistance = theme.fogStartDistance;
            RenderSettings.fogEndDistance = Mathf.Max(theme.fogStartDistance + 1f, theme.fogEndDistance);
        }

        if (theme != null && theme.overrideLighting)
            ApplyThemeLighting(theme, nightActive);
        else
            ApplyDefaultLighting(nightActive);
        DynamicGI.UpdateEnvironment();
    }

    private void ApplyDefaultFog()
    {
        RenderSettings.fog = defaultFogEnabled;
        RenderSettings.fogMode = defaultFogMode;
        RenderSettings.fogColor = defaultFogColor;
        RenderSettings.fogDensity = defaultFogDensity;
        RenderSettings.fogStartDistance = defaultFogStart;
        RenderSettings.fogEndDistance = defaultFogEnd;
    }

    private void ApplyDefaultLighting(bool nightActive)
    {
        RenderSettings.sun = defaultRenderSun;
        RenderSettings.ambientMode = defaultAmbientMode;
        RenderSettings.ambientSkyColor = defaultAmbientSky;
        RenderSettings.ambientEquatorColor = defaultAmbientEquator;
        RenderSettings.ambientGroundColor = defaultAmbientGround;
        RenderSettings.ambientLight = defaultAmbientLight;
        RenderSettings.ambientIntensity = defaultAmbientIntensity * (nightActive ? Mathf.Max(0.25f, nightAmbientMultiplier) : 1f);

        if (defaultSun != null)
        {
            defaultSun.enabled = defaultSunEnabled;
            defaultSun.color = defaultSunColor;
            defaultSun.intensity = defaultSunIntensity * (nightActive ? Mathf.Max(0.15f, nightSunMultiplier) : 1f);
        }
    }

    private void ApplyThemeLighting(ThemeProfile theme, bool nightActive)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = theme.ambientSkyColor;
        RenderSettings.ambientEquatorColor = theme.ambientEquatorColor;
        RenderSettings.ambientGroundColor = theme.ambientGroundColor;
        RenderSettings.ambientIntensity = nightActive ? Mathf.Max(0.15f, theme.nightAmbientIntensity) : theme.dayAmbientIntensity;
        Light sun = theme.sun != null ? theme.sun : defaultSun;

        if (sun != null)
        {
            RenderSettings.sun = sun;
            sun.enabled = true;
            sun.color = theme.sunColor;
            sun.intensity = nightActive ? Mathf.Max(0.08f, theme.nightSunIntensity) : theme.daySunIntensity;
        }
    }

    private int GetThemeIndex()
    {
        if (themes == null || themes.Length == 0)
            return 0;

        string selected = SelectedSeason;
        string themeName = selected == KuuppaKartSeasons.Auto ? KuuppaKartSeasons.GetCurrent() : selected;
        int index = Array.FindIndex(themes, theme => theme != null && theme.displayName == themeName);
        return Mathf.Max(0, index);
    }
}