using UnityEngine;
using UnityEngine.UI;

public sealed class KuuppaKartRetroMode : MonoBehaviour
{
    private const string ModeKey = "KuuppaKart_RetroMode";
    private static readonly int[] Heights = { 0, 64, 90, 120, 180, 240, 360, 480 };
    private static readonly string[] ModeNames =
    {
        "OFF",
        "8-BIT (64p)",
        "TINY (90p)",
        "LOW (120p)",
        "RETRO (180p)",
        "NES (240p)",
        "SHARP (360p)",
        "HI-RES (480p)"
    };

    private Camera targetCamera;
    private RenderTexture renderTexture;
    private Canvas outputCanvas;
    private RawImage outputImage;
    private RenderTexture originalTargetTexture;
    private float originalAspect;
    private bool originalAllowMSAA;

    public static int CurrentMode =>
        Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 0), 0, Heights.Length - 1);

    public static string CurrentModeName => ModeNames[CurrentMode];

    public static void CycleMode()
    {
        int next = (CurrentMode + 1) % ModeNames.Length;
        PlayerPrefs.SetInt(ModeKey, next);
        PlayerPrefs.Save();
    }

    private void LateUpdate()
    {
        int mode = CurrentMode;

        if (mode == 0)
        {
            if (targetCamera != null)
                RestoreCamera();

            return;
        }

        Camera camera = targetCamera;

        if (camera == null || !camera.isActiveAndEnabled)
        {
            camera = FindGameplayCamera();

            if (camera == null)
                return;

            if (targetCamera != camera)
                AttachCamera(camera);
        }

        int height = Heights[mode];
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        int width = Mathf.Max(64, Mathf.RoundToInt(height * aspect));
        width = (width + 1) & ~1;

        if (renderTexture == null ||
            renderTexture.width != width ||
            renderTexture.height != height)
        {
            CreateRenderTexture(width, height);
        }

        if (targetCamera.targetTexture != renderTexture)
            targetCamera.targetTexture = renderTexture;

        targetCamera.aspect = (float)width / height;
    }

    private Camera FindGameplayCamera()
    {
        LookBackCamera follow = FindFirstObjectByType<LookBackCamera>();

        if (follow != null && follow.carCamera != null)
        {
            Camera camera = follow.carCamera.GetComponent<Camera>();

            if (camera != null && camera.isActiveAndEnabled)
                return camera;
        }

        return Camera.main;
    }

    private void AttachCamera(Camera camera)
    {
        if (targetCamera != null)
            RestoreCamera();

        targetCamera = camera;
        originalTargetTexture = camera.targetTexture;
        originalAspect = camera.aspect;
        originalAllowMSAA = camera.allowMSAA;
        camera.allowMSAA = false;
    }

    private void CreateRenderTexture(int width, int height)
    {
        RenderTextureFormat format = targetCamera.allowHDR && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR) ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default;
        RenderTexture next = new RenderTexture(width, height, 24, format)
        {
            name = "KuuppaKart Retro Render",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            antiAliasing = 1,
            useMipMap = false,
            autoGenerateMips = false
        };

        next.Create();

        if (outputCanvas == null)
            CreateOutputCanvas();

        RenderTexture previous = renderTexture;
        renderTexture = next;
        targetCamera.targetTexture = renderTexture;
        outputImage.texture = renderTexture;

        if (previous != null)
        {
            previous.Release();
            Destroy(previous);
        }
    }

    private void CreateOutputCanvas()
    {
        GameObject canvasObject = new GameObject("KuuppaKart Retro Output", typeof(RectTransform), typeof(Canvas));
        outputCanvas = canvasObject.GetComponent<Canvas>();
        outputCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        outputCanvas.overrideSorting = true;
        outputCanvas.sortingOrder = short.MinValue;
        GameObject imageObject = new GameObject("Retro Image", typeof(RectTransform), typeof(RawImage));
        imageObject.transform.SetParent(canvasObject.transform, false);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        outputImage = imageObject.GetComponent<RawImage>();
        outputImage.raycastTarget = false;
        outputImage.color = Color.white;
    }

    private void RestoreCamera()
    {
        if (targetCamera != null)
        {
            if (targetCamera.targetTexture == renderTexture)
                targetCamera.targetTexture = originalTargetTexture;

            targetCamera.aspect = originalAspect;
            targetCamera.allowMSAA = originalAllowMSAA;
        }

        targetCamera = null;
        originalTargetTexture = null;

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }

        if (outputCanvas != null)
        {
            Destroy(outputCanvas.gameObject);
            outputCanvas = null;
            outputImage = null;
        }
    }

    private void OnDestroy()
    {
        RestoreCamera();
    }

    private void OnDisable()
    {
        RestoreCamera();
    }
}