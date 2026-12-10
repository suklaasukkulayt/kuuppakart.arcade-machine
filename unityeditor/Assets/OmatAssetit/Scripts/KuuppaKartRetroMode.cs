using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public sealed class KuuppaKartRetroMode : MonoBehaviour
{
    private const string ModeKey = "KuuppaKart_RetroMode";
    private const int OutputLayer = 31;
    private int sceneCanvasesSceneHandle = -1;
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

    private struct CanvasState
    {
        public Canvas canvas;
        public RenderMode renderMode;
        public Camera worldCamera;
        public float planeDistance;
        public int targetDisplay;
    }

    private readonly List<CanvasState> sceneCanvases = new List<CanvasState>();
    private Camera gameCamera;
    private Camera displayCamera;
    private Canvas outputCanvas;
    private RawImage outputImage;
    private RenderTexture renderTexture;
    private RenderTexture originalTargetTexture;
    private float originalCameraAspect;
    private bool originalAllowMSAA;
    private bool originalCameraStateCaptured;
    private bool sceneCanvasesCaptured;
    private int originalScreenWidth;
    private int originalScreenHeight;
    private FullScreenMode originalFullscreenMode;
    private float originalDisplayAspect = 16f / 9f;
    private bool originalScreenCaptured;
    private int appliedMode = -1;
    private int requestedHeight;
    private int renderWidth;
    private int renderHeight;
    private int resolutionWaitFrames;
    public static int CurrentMode => Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 0), 0, Heights.Length - 1);
    public static string CurrentModeName => ModeNames[CurrentMode];

    public static void CycleMode()
    {
        PlayerPrefs.SetInt(ModeKey, (CurrentMode + 1) % ModeNames.Length);
        PlayerPrefs.Save();
    }

    private void LateUpdate()
    {
        int mode = CurrentMode;

        if (mode != appliedMode)
        {
            appliedMode = mode;

            if (mode == 0)
            {
                DisableRetro();
                return;
            }

            EnableRetro(mode);
        }

        if (mode == 0)
            return;

        if (gameCamera == null || !gameCamera.isActiveAndEnabled)
        {
            Camera found = FindGameplayCamera();
            if (found != null && found != gameCamera)
                AttachCamera(found);
        }

        if (gameCamera == null || !gameCamera.isActiveAndEnabled)
            return;

        if (resolutionWaitFrames > 0)
        {
            resolutionWaitFrames--;
            if (resolutionWaitFrames == 0)
                ResolveRenderSize();
        }

        EnsureRenderTexture();

        if (renderTexture != null && gameCamera.targetTexture != renderTexture)
            gameCamera.targetTexture = renderTexture;

        if (renderTexture != null)
            gameCamera.aspect = (float)renderTexture.width / renderTexture.height;

        int activeSceneHandle = SceneManager.GetActiveScene().handle;
        if (sceneCanvasesCaptured && activeSceneHandle != sceneCanvasesSceneHandle)
        {
            Camera found = FindGameplayCamera();

            if (found != null && found != gameCamera)
                AttachCamera(found);
            else
            {
                RestoreSceneCanvases();
                CaptureSceneCanvases(gameCamera);
            }
        }
    }

    private void EnableRetro(int mode)
    {
        CaptureOriginalScreen();

        requestedHeight = Heights[mode];
        renderHeight = requestedHeight;
        renderWidth = CalculateWidth(renderHeight, originalDisplayAspect);
        FullScreenMode requestedFullscreenMode = originalFullscreenMode;

        if (requestedFullscreenMode == FullScreenMode.ExclusiveFullScreen && Application.platform != RuntimePlatform.WindowsPlayer)
            requestedFullscreenMode = FullScreenMode.FullScreenWindow;

        int screenWidth = renderWidth;
        int screenHeight = renderHeight;

        if (requestedFullscreenMode == FullScreenMode.ExclusiveFullScreen)
        {
            Vector2Int supported = FindClosestSupportedResolution(screenWidth, screenHeight);
            screenWidth = supported.x;
            screenHeight = supported.y;
        }

        Screen.SetResolution(screenWidth, screenHeight, requestedFullscreenMode);
        resolutionWaitFrames = 2;

        Camera camera = FindGameplayCamera();
        if (camera != null)
            AttachCamera(camera);
    }

    private void CaptureOriginalScreen()
    {
        if (originalScreenCaptured)
            return;

        originalScreenWidth = Mathf.Max(1, Screen.width);
        originalScreenHeight = Mathf.Max(1, Screen.height);
        originalFullscreenMode = Screen.fullScreenMode;
        originalDisplayAspect = (float)originalScreenWidth / originalScreenHeight;
        originalScreenCaptured = true;
    }

    private void ResolveRenderSize()
    {
        if (Application.platform == RuntimePlatform.WebGLPlayer &&
            (long)Screen.width * Screen.height < (long)originalScreenWidth * originalScreenHeight)
        {
            renderWidth = Mathf.Max(64, Screen.width & ~1);
            renderHeight = Mathf.Max(64, Screen.height & ~1);
            return;
        }

        renderHeight = requestedHeight;
        renderWidth = CalculateWidth(renderHeight, originalDisplayAspect);
    }

    private static int CalculateWidth(int height, float aspect)
    {
        return Mathf.Max(64, Mathf.RoundToInt(height * aspect)) & ~1;
    }

    private static Vector2Int FindClosestSupportedResolution(int width, int height)
    {
        Resolution[] supported = Screen.resolutions;
        if (supported == null || supported.Length == 0)
            return new Vector2Int(width, height);

        float aspect = (float)width / height;
        Resolution best = supported[0];
        float bestScore = float.PositiveInfinity;

        for (int i = 0; i < supported.Length; i++)
        {
            Resolution candidate = supported[i];
            float candidateAspect = (float)candidate.width / Mathf.Max(1, candidate.height);
            float score = Mathf.Abs(candidate.height - height) + Mathf.Abs(candidate.width - width) * 0.25f + Mathf.Abs(candidateAspect - aspect) * 10000f;

            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return new Vector2Int(best.width, best.height);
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

        Camera main = Camera.main;
        return main != displayCamera && main != null && main.isActiveAndEnabled ? main : null;
    }

    private void AttachCamera(Camera camera)
    {
        if (camera == null || gameCamera == camera)
            return;

        RestoreGameCamera();
        RestoreSceneCanvases();
        gameCamera = camera;
        originalTargetTexture = camera.targetTexture;
        originalCameraAspect = camera.aspect;
        originalAllowMSAA = camera.allowMSAA;
        originalCameraStateCaptured = true;
        camera.allowMSAA = false;
        CaptureSceneCanvases(camera);
        EnsureOutputSystem();
    }

    private void CaptureSceneCanvases(Camera camera)
    {
        if (sceneCanvasesCaptured)
            return;

        sceneCanvases.Clear();
        int activeSceneHandle = SceneManager.GetActiveScene().handle;
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null || canvas.gameObject.scene.handle != activeSceneHandle || canvas.renderMode == RenderMode.WorldSpace)
                continue;

            sceneCanvases.Add(new CanvasState
            {
                canvas = canvas,
                renderMode = canvas.renderMode,
                worldCamera = canvas.worldCamera,
                planeDistance = canvas.planeDistance,
                targetDisplay = canvas.targetDisplay
            });
        }

        sceneCanvasesSceneHandle = activeSceneHandle;
        sceneCanvasesCaptured = true;
        ApplyCanvasCamera(camera);
    }

    private void ApplyCanvasCamera(Camera camera)
    {
        for (int i = 0; i < sceneCanvases.Count; i++)
        {
            Canvas canvas = sceneCanvases[i].canvas;
            if (canvas == null)
                continue;

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + 0.01f;
            canvas.targetDisplay = camera.targetDisplay;
        }
    }

    private void RestoreSceneCanvases()
    {
        for (int i = 0; i < sceneCanvases.Count; i++)
        {
            CanvasState state = sceneCanvases[i];
            if (state.canvas == null)
                continue;

            state.canvas.renderMode = state.renderMode;
            state.canvas.worldCamera = state.worldCamera;
            state.canvas.planeDistance = state.planeDistance;
            state.canvas.targetDisplay = state.targetDisplay;
        }

        sceneCanvases.Clear();
        sceneCanvasesCaptured = false;
        sceneCanvasesSceneHandle = -1;
    }

    private void EnsureOutputSystem()
    {
        if (displayCamera == null)
        {
            GameObject cameraObject = new GameObject("KuuppaKart Retro Display Camera");
            displayCamera = cameraObject.AddComponent<Camera>();
            displayCamera.clearFlags = CameraClearFlags.SolidColor;
            displayCamera.backgroundColor = Color.black;
            displayCamera.cullingMask = 1 << OutputLayer;
            displayCamera.depth = 1000f;
            displayCamera.targetDisplay = 0;
            displayCamera.orthographic = true;
            displayCamera.nearClipPlane = 0.1f;
            displayCamera.farClipPlane = 10f;
            displayCamera.allowHDR = false;
            displayCamera.allowMSAA = false;
            UniversalAdditionalCameraData cameraData = displayCamera.GetComponent<UniversalAdditionalCameraData>();
            if (cameraData == null)
                cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderType = CameraRenderType.Base;
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = false;
            cameraData.antialiasing = AntialiasingMode.None;
            cameraObject.transform.SetParent(transform, false);
        }

        if (outputCanvas != null)
            return;

        GameObject canvasObject = new GameObject("KuuppaKart Retro Output", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        SetLayerRecursively(canvasObject, OutputLayer);
        outputCanvas = canvasObject.GetComponent<Canvas>();
        outputCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        outputCanvas.worldCamera = displayCamera;
        outputCanvas.planeDistance = 1f;
        outputCanvas.overrideSorting = true;
        outputCanvas.sortingOrder = short.MaxValue;
        outputCanvas.targetDisplay = 0;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        GameObject imageObject = new GameObject("Retro Image", typeof(RectTransform), typeof(RawImage));
        imageObject.transform.SetParent(canvasObject.transform, false);
        SetLayerRecursively(imageObject, OutputLayer);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        outputImage = imageObject.GetComponent<RawImage>();
        outputImage.raycastTarget = false;
        outputImage.color = Color.white;
        canvasObject.transform.SetParent(transform, false);
    }

    private void EnsureRenderTexture()
    {
        if (renderWidth <= 0 || renderHeight <= 0 || gameCamera == null)
            return;

        if (renderTexture != null && renderTexture.width == renderWidth && renderTexture.height == renderHeight)
            return;

        EnsureOutputSystem();

        RenderTextureFormat format = gameCamera.allowHDR && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR) ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default;
        RenderTexture next = new RenderTexture(renderWidth, renderHeight, 24, format)
        {
            name = "KuuppaKart Retro Render",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            antiAliasing = 1,
            useMipMap = false,
            autoGenerateMips = false
        };

        if (!next.Create())
        {
            Destroy(next);
            Debug.LogError("KuuppaKartRetroMode: RenderTexture creation failed.");
            return;
        }

        RenderTexture previous = renderTexture;
        renderTexture = next;
        gameCamera.targetTexture = renderTexture;
        outputImage.texture = renderTexture;

        if (previous != null)
        {
            previous.Release();
            Destroy(previous);
        }
    }

    private static void SetLayerRecursively(GameObject root, int layer)
    {
        root.layer = layer;
        foreach (Transform child in root.transform)
            SetLayerRecursively(child.gameObject, layer);
    }

    private void RestoreGameCamera()
    {
        if (gameCamera != null && originalCameraStateCaptured)
        {
            if (gameCamera.targetTexture == renderTexture)
                gameCamera.targetTexture = originalTargetTexture;

            gameCamera.aspect = originalCameraAspect;
            gameCamera.allowMSAA = originalAllowMSAA;
        }

        gameCamera = null;
        originalTargetTexture = null;
        originalCameraStateCaptured = false;
    }

    private void DisableRetro()
    {
        RestoreGameCamera();
        RestoreSceneCanvases();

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

        if (displayCamera != null)
        {
            Destroy(displayCamera.gameObject);
            displayCamera = null;
        }
        renderWidth = 0;
        renderHeight = 0;
        resolutionWaitFrames = 0;
        if (originalScreenCaptured)
        {
            Screen.SetResolution(originalScreenWidth, originalScreenHeight, originalFullscreenMode);
            originalScreenCaptured = false;
        }
    }

    private void OnDisable()
    {
        DisableRetro();
        appliedMode = -1;
    }

    private void OnDestroy()
    {
        DisableRetro();
    }
}