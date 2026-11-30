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

    private Camera mapCamera;
    private Texture2D arrowTexture;
    private Sprite arrowSprite;

    private void Start()
    {
        if (mapImage == null)
            mapImage = GetComponent<RawImage>();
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
        if (mapCamera == null)
            return;

        Rect mapRect = mapImage.rectTransform.rect;
        if (mapRect.width <= 0f || mapRect.height <= 0f)
            return;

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

            Transform target = isPlayerMarker ? FindPlayerTarget(players) : FindClosestAITarget(aiCars, marker.anchoredPosition, mapRect);
            if (target == null)
                continue;

            CarAIInfo info = target.GetComponent<CarAIInfo>();
            if (info == null)
                info = target.GetComponentInParent<CarAIInfo>();
            Color mapColor = info != null ? info.carColor : isPlayerMarker ? new Color(0.5f, 1f, 0.12f, 1f) : new Color(0.02f, 0.78f, 1f, 1f);

            Transform coreTransform = marker.Find("Marker Core");
            Transform ringTransform = marker.Find("White Ring");
            Transform glowTransform = marker.Find("Glow");
            Image core = coreTransform != null ? coreTransform.GetComponent<Image>() : null;
            Image border = ringTransform != null ? ringTransform.GetComponent<Image>() : null;
            Image glow = glowTransform != null ? glowTransform.GetComponent<Image>() : null;

            if (core != null)
            {
                core.color = mapColor;
                if (isPlayerMarker && playerDirectionArrow)
                {
                    core.sprite = arrowSprite;
                    RectTransform coreRect = core.rectTransform;
                    coreRect.sizeDelta = Vector2.one * Mathf.Max(4f, marker.sizeDelta.x * playerArrowScale);
                }
                else
                {
                    RectTransform coreRect = core.rectTransform;
                    coreRect.sizeDelta = Vector2.one * marker.sizeDelta.x * (isPlayerMarker ? 0.72f : 0.72f * aiMarkerScale);
                }
            }

            if (border != null)
            {
                border.color = Color.black;
                border.rectTransform.sizeDelta = Vector2.one * marker.sizeDelta.x * (isPlayerMarker ? playerBorderScale : 0.92f);
            }
            if (glow != null)
            {
                glow.gameObject.SetActive(isPlayerMarker);
                if (isPlayerMarker)
                    glow.color = new Color(mapColor.r, mapColor.g, mapColor.b, 0.95f);
            }

            if (isPlayerMarker && playerDirectionArrow)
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