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

    private Camera mapCamera;
    private Minimap minimap;
    private Texture2D arrowTexture;
    private Sprite arrowSprite;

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

        if (mapCamera == null)
        {
            GameObject cameraObject = GameObject.Find("Track Minimap Camera");
            if (cameraObject != null)
                mapCamera = cameraObject.GetComponent<Camera>();
        }

        Rect mapRect = mapImage.rectTransform.rect;
        float aiBorderThickness = minimap != null ? minimap.AIBorderThickness : 4f;
        bool validMapRect = mapRect.width > 0f && mapRect.height > 0f;
        Player[] players = FindObjectsByType<Player>(FindObjectsSortMode.None);
        AICar[] aiCars = FindObjectsByType<AICar>(FindObjectsSortMode.None);

        for (int i = 0; i < mapImage.transform.childCount; i++)
        {
            Transform child = mapImage.transform.GetChild(i);
            RectTransform marker = child as RectTransform;
            if (marker == null)
                continue;

            bool isPlayerMarker = marker.name.Contains("Player Minimap Dot");
            bool isAIMarker = marker.name.Contains("AI Minimap Dot");
            if (!isPlayerMarker && !isAIMarker)
                continue;

            Transform coreTransform = marker.Find("Marker Core");
            Transform borderTransform = isAIMarker ? marker.Find("AI Black Border") : marker.Find("White Ring");
            Transform legacyRingTransform = marker.Find("White Ring");
            Transform glowTransform = marker.Find("Glow");
            Image core = coreTransform != null ? coreTransform.GetComponent<Image>() : null;
            Image border = borderTransform != null ? borderTransform.GetComponent<Image>() : null;
            Image glow = glowTransform != null ? glowTransform.GetComponent<Image>() : null;

            Transform target = isPlayerMarker
                ? FindPlayerTarget(players)
                : validMapRect && mapCamera != null ? FindClosestAITarget(aiCars, marker.anchoredPosition, mapRect) : null;

            Color mapColor = isPlayerMarker
                ? new Color(0.5f, 1f, 0.12f, 1f)
                : new Color(0.02f, 0.78f, 1f, 1f);

            if (target != null)
            {
                CarAIInfo info = target.GetComponent<CarAIInfo>();
                if (info == null)
                    info = target.GetComponentInParent<CarAIInfo>();
                if (info != null)
                    mapColor = info.carColor;
            }
            else if (core != null)
            {
                mapColor = core.color;
            }

            if (isAIMarker)
                mapColor = BrightenAIColor(mapColor);

            if (core != null)
            {
                if (isAIMarker || target != null)
                    core.color = mapColor;

                RectTransform coreRect = core.rectTransform;
                if (isPlayerMarker && playerDirectionArrow)
                {
                    core.sprite = arrowSprite;
                    coreRect.sizeDelta = Vector2.one * Mathf.Max(4f, marker.sizeDelta.x * playerArrowScale);
                }
                else
                {
                    coreRect.sizeDelta = Vector2.one * marker.sizeDelta.x * 0.72f * (isAIMarker ? aiMarkerScale : 1f);
                }
            }

            if (isAIMarker && core != null && border == null)
            {
                GameObject borderObject = new GameObject("AI Black Border", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                borderObject.transform.SetParent(marker, false);
                SetupBorderTransform(borderObject.GetComponent<RectTransform>());
                border = borderObject.GetComponent<Image>();
                borderTransform = borderObject.transform;
            }

            if (isAIMarker && legacyRingTransform != null && legacyRingTransform != borderTransform)
                legacyRingTransform.gameObject.SetActive(false);

            if (border != null)
            {
                border.gameObject.SetActive(true);
                border.enabled = true;
                border.color = Color.black;
                RectTransform borderRect = border.rectTransform;
                if (isAIMarker && core != null)
                {
                    float coreSize = Mathf.Max(core.rectTransform.sizeDelta.x, core.rectTransform.sizeDelta.y);
                    borderRect.sizeDelta = Vector2.one * (coreSize + aiBorderThickness * 2f);
                    if (core.sprite != null)
                        border.sprite = core.sprite;
                }
                else
                {
                    borderRect.sizeDelta = Vector2.one * marker.sizeDelta.x * playerBorderScale;
                }
                borderRect.anchoredPosition = Vector2.zero;
                borderRect.localScale = Vector3.one;
                border.raycastTarget = false;
                if (coreTransform != null && border.transform.GetSiblingIndex() > coreTransform.GetSiblingIndex())
                    border.transform.SetSiblingIndex(coreTransform.GetSiblingIndex());
            }

            if (glow != null)
            {
                glow.gameObject.SetActive(true);
                RectTransform glowRect = glow.rectTransform;
                glowRect.localScale = isAIMarker ? Vector3.one * (minimap != null ? minimap.AIGlowScale : 1.45f) : Vector3.one;
                glow.color = isAIMarker
                    ? new Color(mapColor.r, mapColor.g, mapColor.b, minimap != null ? minimap.AIGlowOpacity : 0.9f)
                    : new Color(mapColor.r, mapColor.g, mapColor.b, 0.8f);
                glow.raycastTarget = false;
                glow.transform.SetAsFirstSibling();
            }

            if (isPlayerMarker && playerDirectionArrow && target != null)
            {
                Vector3 forward = target.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > 0.0001f)
                {
                    float angle = Mathf.Atan2(forward.z, forward.x) * Mathf.Rad2Deg - 90f;
                    marker.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
            }
            else
            {
                marker.localRotation = Quaternion.identity;
            }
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