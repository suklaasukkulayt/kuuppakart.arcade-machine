using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(1200)]
public class MinimapMarkerEnhancer : MonoBehaviour
{
    [SerializeField] private RawImage mapImage;
    [SerializeField] private bool playerDirectionArrow = true;
    [SerializeField, Min(1.05f)] private float playerBorderScale = 1.28f;
    [SerializeField, Range(0.1f, 1f)] private float playerArrowScale = 0.42f;
    [SerializeField, Min(0.1f)] private float aiMarkerScale = 1f;

    private sealed class MarkerData
    {
        public RectTransform marker;
        public Transform target;
        public bool isPlayer;
        public Image core;
        public RectTransform coreRect;
        public Image border;
        public RectTransform borderRect;
        public Image glow;
        public RectTransform glowRect;
    }

    private readonly List<MarkerData> markers = new List<MarkerData>();
    private Camera mapCamera;
    private Minimap minimap;
    private Texture2D arrowTexture;
    private Sprite arrowSprite;
    private int cachedChildCount = -1;

    private void Start()
    {
        if (mapImage == null)
            mapImage = GetComponent<RawImage>();
        minimap = GetComponent<Minimap>();
        CreateArrowSprite();
    }

    private void LateUpdate()
    {
        if (mapImage == null)
            return;

        bool cameraFound = false;
        if (mapCamera == null)
        {
            GameObject cameraObject = GameObject.Find("Track Minimap Camera");
            if (cameraObject != null)
            {
                mapCamera = cameraObject.GetComponent<Camera>();
                cameraFound = mapCamera != null;
            }
        }

        int childCount = mapImage.transform.childCount;
        if (childCount != cachedChildCount || (markers.Count == 0 && childCount > 0) || cameraFound)
            RefreshMarkers();

        for (int i = 0; i < markers.Count; i++)
        {
            MarkerData data = markers[i];
            if (data.marker == null || data.target == null)
                continue;
            if (!data.isPlayer || !playerDirectionArrow)
                continue;

            Vector3 forward = data.target.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                continue;

            float angle = Mathf.Atan2(forward.z, forward.x) * Mathf.Rad2Deg - 90f;
            data.marker.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private void RefreshMarkers()
    {
        markers.Clear();
        cachedChildCount = mapImage.transform.childCount;

        Player[] players = FindObjectsByType<Player>(FindObjectsSortMode.None);
        AICar[] aiCars = FindObjectsByType<AICar>(FindObjectsSortMode.None);
        Rect mapRect = mapImage.rectTransform.rect;
        bool validMapRect = mapRect.width > 0f && mapRect.height > 0f;
        float aiBorderThickness = minimap != null ? minimap.AIBorderThickness : 4f;

        for (int i = 0; i < mapImage.transform.childCount; i++)
        {
            RectTransform marker = mapImage.transform.GetChild(i) as RectTransform;
            if (marker == null)
                continue;

            bool isPlayer = marker.name.Contains("Player Minimap Dot");
            bool isAI = marker.name.Contains("AI Minimap Dot");
            if (!isPlayer && !isAI)
                continue;

            Transform target = isPlayer ? FindPlayerTarget(players) : validMapRect ? FindClosestAITarget(aiCars, marker.anchoredPosition, mapRect) : null;

            MarkerData data = new MarkerData
            {
                marker = marker,
                target = target,
                isPlayer = isPlayer
            };

            Transform coreTransform = marker.Find("Marker Core");
            Transform borderTransform = marker.Find(isAI ? "AI Black Border" : "White Ring");
            Transform legacyRingTransform = marker.Find("White Ring");
            Transform glowTransform = marker.Find("Glow");
            data.core = coreTransform != null ? coreTransform.GetComponent<Image>() : null;
            data.coreRect = coreTransform as RectTransform;
            data.border = borderTransform != null ? borderTransform.GetComponent<Image>() : null;
            data.borderRect = borderTransform as RectTransform;
            data.glow = glowTransform != null ? glowTransform.GetComponent<Image>() : null;
            data.glowRect = glowTransform as RectTransform;
            Color mapColor = isPlayer ? new Color(0.5f, 1f, 0.12f, 1f) : new Color(0.02f, 0.78f, 1f, 1f);
            bool hasMinimapOverride = false;

            if (target != null)
            {
                CarAIInfo info = target.GetComponent<CarAIInfo>();
                if (info == null)
                    info = target.GetComponentInParent<CarAIInfo>();
                if (info != null)
                {
                    mapColor = info.carColor;
                    hasMinimapOverride = info.carDefinition != null && info.carDefinition.overrideMinimapColor;
                }
            }
            else if (data.core != null)
            {
                mapColor = data.core.color;
            }

            if (isAI && !hasMinimapOverride)
                mapColor = BrightenAIColor(mapColor);

            if (data.core != null)
            {
                if (isAI || target != null)
                    data.core.color = mapColor;

                if (data.coreRect != null)
                {
                    if (isPlayer && playerDirectionArrow)
                    {
                        data.core.sprite = arrowSprite;
                        data.coreRect.sizeDelta = Vector2.one * Mathf.Max(4f, marker.sizeDelta.x * playerArrowScale);
                    }
                    else
                    {
                        data.coreRect.sizeDelta = Vector2.one * marker.sizeDelta.x * 0.72f * (isAI ? aiMarkerScale : 1f);
                    }
                }
            }

            if (isAI && data.core != null && data.border == null)
            {
                GameObject borderObject = new GameObject("AI Black Border", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                borderObject.transform.SetParent(marker, false);
                data.borderRect = borderObject.GetComponent<RectTransform>();
                SetupBorderTransform(data.borderRect);
                data.border = borderObject.GetComponent<Image>();
            }

            if (isAI && legacyRingTransform != null && legacyRingTransform != (data.border != null ? data.border.transform : null))
                legacyRingTransform.gameObject.SetActive(false);

            if (data.border != null)
            {
                data.border.gameObject.SetActive(true);
                data.border.enabled = true;
                data.border.color = isAI ? Color.black : Color.white;

                if (data.borderRect != null)
                {
                    if (isAI && data.coreRect != null)
                    {
                        float coreSize = Mathf.Max(data.coreRect.sizeDelta.x, data.coreRect.sizeDelta.y);
                        data.borderRect.sizeDelta = Vector2.one * (coreSize + aiBorderThickness * 2f);
                        if (data.core != null && data.core.sprite != null)
                            data.border.sprite = data.core.sprite;
                    }
                    else
                    {
                        data.borderRect.sizeDelta = Vector2.one * marker.sizeDelta.x * playerBorderScale;
                    }
                    data.borderRect.anchoredPosition = Vector2.zero;
                    data.borderRect.localScale = Vector3.one;
                }
                data.border.raycastTarget = false;
                if (data.coreRect != null && data.border.transform.GetSiblingIndex() > data.coreRect.GetSiblingIndex())
                    data.border.transform.SetSiblingIndex(data.coreRect.GetSiblingIndex());
            }

            if (data.glow != null)
            {
                data.glow.gameObject.SetActive(true);
                if (data.glowRect != null)
                    data.glowRect.localScale = isAI ? Vector3.one * (minimap != null ? minimap.AIGlowScale : 1.45f) : Vector3.one;
                data.glow.color = isAI ? new Color(mapColor.r, mapColor.g, mapColor.b, minimap != null ? minimap.AIGlowOpacity : 0.9f) : new Color(mapColor.r, mapColor.g, mapColor.b, 0.8f);
                data.glow.raycastTarget = false;
                data.glow.transform.SetAsFirstSibling();
            }

            if (!isPlayer)
                marker.localRotation = Quaternion.identity;
            markers.Add(data);
        }
    }

    private Color BrightenAIColor(Color source)
    {
        Color.RGBToHSV(source, out float hue, out float saturation, out float value);
        if (saturation > 0.08f)
            saturation = Mathf.Max(saturation, minimap != null ? minimap.AIMinimumSaturation : 0.82f);
        value = Mathf.Max(value, minimap != null ? minimap.AIMinimumBrightness : 0.96f);
        Color bright = Color.HSVToRGB(hue, saturation, value);
        bright.a = source.a;
        return bright;
    }

    private void SetupBorderTransform(RectTransform rect)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private Transform FindPlayerTarget(Player[] players)
    {
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null && players[i].gameObject.activeInHierarchy)
                return players[i].transform;
        }
        return null;
    }

    private Transform FindClosestAITarget(AICar[] aiCars, Vector2 markerPosition, Rect mapRect)
    {
        if (mapCamera == null)
            return null;

        Transform closest = null;
        float closestDistance = float.MaxValue;
        float halfWidth = mapCamera.orthographicSize * mapCamera.aspect;
        float halfHeight = mapCamera.orthographicSize;

        for (int i = 0; i < aiCars.Length; i++)
        {
            AICar ai = aiCars[i];
            if (ai == null || !ai.gameObject.activeInHierarchy)
                continue;

            float nx = (ai.transform.position.x - mapCamera.transform.position.x) / Mathf.Max(0.01f, halfWidth);
            float ny = (ai.transform.position.z - mapCamera.transform.position.z) / Mathf.Max(0.01f, halfHeight);
            Vector2 expected = new Vector2(nx * mapRect.width * 0.5f, ny * mapRect.height * 0.5f);
            float distance = (expected - markerPosition).sqrMagnitude;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = ai.transform;
            }
        }
        return closest;
    }

    private void CreateArrowSprite()
    {
        const int size = 64;
        arrowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        arrowTexture.name = "Player Minimap Arrow";
        arrowTexture.filterMode = FilterMode.Bilinear;
        arrowTexture.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            float t = y / (float)(size - 1);
            float halfWidth = Mathf.Lerp(0.42f, 0.015f, t);
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / size - 0.5f);
                bool inside = t <= 0.88f && dx <= halfWidth;
                arrowTexture.SetPixel(x, y, inside ? Color.white : Color.clear);
            }
        }

        arrowTexture.Apply();
        arrowSprite = Sprite.Create(arrowTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private void OnDestroy()
    {
        if (arrowSprite != null)
            Destroy(arrowSprite);
        if (arrowTexture != null)
            Destroy(arrowTexture);
    }
}