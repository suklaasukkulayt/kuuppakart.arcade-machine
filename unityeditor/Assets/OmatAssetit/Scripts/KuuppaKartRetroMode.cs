using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class KuuppaKartRetroMode : MonoBehaviour
{
    private const string ModeKey = "KuuppaKart_RetroMode";
    private const float RetroCameraNearClip = 0.01f;
    private const float RetroCanvasPlaneDistance = 0.1f;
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
        public CanvasScaler scaler;
        public CanvasScaler.ScaleMode scalerMode;
        public float scalerFactor;
        public GraphicRaycaster originalRaycaster;
        public bool originalRaycasterEnabled;
        public KuuppaKartRetroGraphicRaycaster retroRaycaster;
    }

    private readonly List<CanvasState> sceneCanvases = new List<CanvasState>();
    private Camera gameCamera;
    private Camera outputCamera;
    private Canvas outputCanvas;
    private RawImage outputImage;
    private RenderTexture renderTexture;
    private RenderTexture originalTargetTexture;
    private float originalCameraAspect;
    private float originalCameraNearClip;
    private bool originalAllowMSAA;
    private int originalCullingMask;
    private bool originalCameraStateCaptured;
    private bool sceneCanvasesCaptured;
    private bool useRenderTextureFallback;
    private int sceneCanvasesSceneHandle = -1;
    private int originalScreenWidth;
    private int originalScreenHeight;
    private FullScreenMode originalFullscreenMode;
    private float originalDisplayAspect = 16f / 9f;
    private bool originalScreenCaptured;
    private int appliedMode = -1;
    private int requestedWidth;
    private int requestedHeight;
    private int resolutionWaitFrames;
    private static KuuppaKartRetroMode activeInstance;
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
            if (appliedMode > 0)
                DisableRetro(false);

            appliedMode = mode;

            if (mode == 0)
            {
                DisableRetro(true);
                return;
            }

            EnableRetro(mode);
        }

        if (mode == 0)
            return;

        if (resolutionWaitFrames > 0)
        {
            resolutionWaitFrames--;
            if (resolutionWaitFrames == 0)
                ResolveResolutionMode();
        }

        if (!useRenderTextureFallback || resolutionWaitFrames > 0)
            return;

        if (gameCamera == null || !gameCamera.isActiveAndEnabled)
        {
            Camera found = FindGameplayCamera();
            if (found != null)
                AttachCamera(found);
        }

        if (gameCamera == null || !gameCamera.isActiveAndEnabled)
            return;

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

        EnsureRenderTexture();
    }

    private void OnEnable() => activeInstance = this;

    public static void SetRaycasterEnabled(GraphicRaycaster raycaster, bool enabled)
    {
        if (raycaster == null)
            return;

        if (raycaster.TryGetComponent(out KuuppaKartRetroGraphicRaycaster retro) && retro != raycaster && retro.RetroActive)
        {
            if (raycaster.enabled)
                raycaster.enabled = false;
            if (retro.enabled != enabled)
                retro.enabled = enabled;
            return;
        }

        if (raycaster.enabled != enabled)
            raycaster.enabled = enabled;
    }

    public static Vector2 MapPointerPosition(Vector2 position, Camera eventCamera)
    {
        var instance = activeInstance;
        if (instance == null || !instance.useRenderTextureFallback ||
            instance.renderTexture == null || eventCamera != instance.gameCamera)
            return position;

        return new Vector2(position.x * instance.renderTexture.width / Mathf.Max(1, Screen.width), position.y * instance.renderTexture.height / Mathf.Max(1, Screen.height));
    }

    private void EnableRetro(int mode)
    {
        CaptureOriginalScreen();
        requestedHeight = Heights[mode];
        requestedWidth = CalculateWidth(requestedHeight, originalDisplayAspect);

        if (Application.platform == RuntimePlatform.WebGLPlayer)
        {
            useRenderTextureFallback = true;
            resolutionWaitFrames = 0;
            Camera camera = FindGameplayCamera();
            if (camera != null)
                AttachCamera(camera);
            return;
        }

        FullScreenMode requestedFullscreenMode = originalFullscreenMode;
        if (requestedFullscreenMode == FullScreenMode.ExclusiveFullScreen && Application.platform != RuntimePlatform.WindowsPlayer)
            requestedFullscreenMode = FullScreenMode.FullScreenWindow;

        useRenderTextureFallback = false;
        resolutionWaitFrames = 5;
        Screen.SetResolution(requestedWidth, requestedHeight, requestedFullscreenMode);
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

    private void ResolveResolutionMode()
    {
        if (Screen.width == requestedWidth && Screen.height == requestedHeight)
        {
            useRenderTextureFallback = false;
            return;
        }

        useRenderTextureFallback = true;
        Camera camera = FindGameplayCamera();
        if (camera != null)
            AttachCamera(camera);
    }

    private static int CalculateWidth(int height, float aspect)
    {
        return Mathf.Max(64, Mathf.RoundToInt(height * aspect)) & ~1;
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
        return main != null && main.isActiveAndEnabled ? main : null;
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
        originalCameraNearClip = camera.nearClipPlane;
        originalAllowMSAA = camera.allowMSAA;
        originalCullingMask = camera.cullingMask;
        originalCameraStateCaptured = true;
        camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, RetroCameraNearClip);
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
            if (canvas == null || !canvas.isRootCanvas || canvas.gameObject.scene.handle != activeSceneHandle || canvas.renderMode == RenderMode.WorldSpace)
                continue;

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            sceneCanvases.Add(new CanvasState
            {
                canvas = canvas,
                renderMode = canvas.renderMode,
                worldCamera = canvas.worldCamera,
                planeDistance = canvas.planeDistance,
                targetDisplay = canvas.targetDisplay,
                scaler = scaler,
                scalerMode = scaler != null ? scaler.uiScaleMode : CanvasScaler.ScaleMode.ConstantPixelSize,
                scalerFactor = scaler != null ? scaler.scaleFactor : 1f
            });
        }

        sceneCanvasesSceneHandle = activeSceneHandle;
        sceneCanvasesCaptured = true;
        ApplyCanvasCamera(camera);
        Canvas.ForceUpdateCanvases();
    }

    private void ApplyCanvasCamera(Camera camera)
    {
        int uiLayerMask = 0;

        for (int i = 0; i < sceneCanvases.Count; i++)
        {
            CanvasState state = sceneCanvases[i];
            Canvas canvas = state.canvas;
            if (canvas == null)
                continue;

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = Mathf.Min(Mathf.Max(RetroCanvasPlaneDistance, camera.nearClipPlane + 0.02f), camera.farClipPlane - 0.01f);
            canvas.targetDisplay = camera.targetDisplay;
            GraphicRaycaster original = canvas.GetComponent<GraphicRaycaster>();
            if (original is KuuppaKartRetroGraphicRaycaster) original = null;
            state.originalRaycaster = original;
            state.originalRaycasterEnabled = original != null && original.enabled;
            state.retroRaycaster = canvas.GetComponent<KuuppaKartRetroGraphicRaycaster>();

            if (state.retroRaycaster == null)
            {
                state.retroRaycaster = canvas.gameObject.AddComponent<KuuppaKartRetroGraphicRaycaster>();
                if (original != null)
                {
                    state.retroRaycaster.ignoreReversedGraphics = original.ignoreReversedGraphics;
                    state.retroRaycaster.blockingObjects = original.blockingObjects;
                    state.retroRaycaster.blockingMask = original.blockingMask;
                }
            }

            if (original != null) original.enabled = false;
            state.retroRaycaster.RetroActive = true;
            state.retroRaycaster.enabled = original == null || state.originalRaycasterEnabled;
            uiLayerMask |= GetLayerMask(canvas.transform);

            if (state.scaler != null)
            {
                float scale = CalculateCanvasScale(state.scaler, requestedWidth, requestedHeight);
                state.scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                state.scaler.scaleFactor = scale;
            }
            sceneCanvases[i] = state;
        }

        camera.cullingMask |= uiLayerMask;
    }

    private static int GetLayerMask(Transform root)
    {
        int mask = 1 << root.gameObject.layer;
        for (int i = 0; i < root.childCount; i++)
            mask |= GetLayerMask(root.GetChild(i));
        return mask;
    }

    private static float CalculateCanvasScale(CanvasScaler scaler, int width, int height)
    {
        if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
            return scaler.scaleFactor;

        Vector2 reference = scaler.referenceResolution;
        float widthScale = width / Mathf.Max(1f, reference.x);
        float heightScale = height / Mathf.Max(1f, reference.y);

        if (scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand)
            return Mathf.Min(widthScale, heightScale);
        if (scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink)
            return Mathf.Max(widthScale, heightScale);

        float logWidth = Mathf.Log(widthScale, 2f);
        float logHeight = Mathf.Log(heightScale, 2f);
        return Mathf.Pow(2f, Mathf.Lerp(logWidth, logHeight, scaler.matchWidthOrHeight));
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
            if (state.retroRaycaster != null)
            {
                bool wanted = state.retroRaycaster.enabled;
                state.retroRaycaster.RetroActive = false;
                state.retroRaycaster.enabled = false;
                if (state.originalRaycaster != null)
                    state.originalRaycaster.enabled = wanted;
            }
            else if (state.originalRaycaster != null)
            {
                state.originalRaycaster.enabled = state.originalRaycasterEnabled;
            }

            if (state.scaler != null)
            {
                state.scaler.uiScaleMode = state.scalerMode;
                state.scaler.scaleFactor = state.scalerFactor;
            }
        }

        sceneCanvases.Clear();
        sceneCanvasesCaptured = false;
        sceneCanvasesSceneHandle = -1;
        Canvas.ForceUpdateCanvases();
    }

    private void EnsureOutputSystem()
    {
        if (outputCamera == null)
        {
            GameObject cameraObject = new GameObject("KuuppaKart Retro Output Camera");
            cameraObject.transform.SetParent(transform, false);
            outputCamera = cameraObject.AddComponent<Camera>();
            outputCamera.clearFlags = CameraClearFlags.Nothing;
            outputCamera.cullingMask = 0;
            outputCamera.depth = -1000f;
            outputCamera.targetDisplay = 0;
            outputCamera.allowHDR = false;
            outputCamera.allowMSAA = false;
            UniversalAdditionalCameraData cameraData = cameraObject.GetComponent<UniversalAdditionalCameraData>();
            if (cameraData == null)
                cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderType = CameraRenderType.Base;
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = false;
            cameraData.antialiasing = AntialiasingMode.None;
        }

        if (outputCanvas != null)
            return;

        GameObject canvasObject = new GameObject("KuuppaKart Retro Output", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        outputCanvas = canvasObject.GetComponent<Canvas>();
        outputCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        outputCanvas.overrideSorting = true;
        outputCanvas.sortingOrder = short.MinValue;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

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

    private void EnsureRenderTexture()
    {
        if (!useRenderTextureFallback || gameCamera == null)
            return;

        if (renderTexture != null && renderTexture.width == requestedWidth && renderTexture.height == requestedHeight)
        {
            if (gameCamera.targetTexture != renderTexture)
                gameCamera.targetTexture = renderTexture;
            if (outputImage != null && outputImage.texture != renderTexture)
                outputImage.texture = renderTexture;
            return;
        }

        EnsureOutputSystem();
        RenderTextureFormat format = gameCamera.allowHDR && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR)
            ? RenderTextureFormat.DefaultHDR
            : RenderTextureFormat.Default;
        RenderTexture next = new RenderTexture(requestedWidth, requestedHeight, 24, format)
        {
            name = "KuuppaKart Retro Fallback",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            antiAliasing = 1,
            useMipMap = false,
            autoGenerateMips = false
        };

        if (!next.Create())
        {
            Destroy(next);
            Debug.LogError("KuuppaKartRetroMode: RenderTexture fallback creation failed.");
            useRenderTextureFallback = false;
            RestoreGameCamera();
            RestoreSceneCanvases();
            DestroyOutputSystem();
            return;
        }

        RenderTexture previous = renderTexture;
        renderTexture = next;
        gameCamera.targetTexture = renderTexture;
        gameCamera.aspect = (float)requestedWidth / requestedHeight;
        outputImage.texture = renderTexture;

        if (previous != null)
        {
            previous.Release();
            Destroy(previous);
        }
    }

    private void RestoreGameCamera()
    {
        if (gameCamera != null && originalCameraStateCaptured)
        {
            if (gameCamera.targetTexture == renderTexture)
                gameCamera.targetTexture = originalTargetTexture;

            gameCamera.aspect = originalCameraAspect;
            gameCamera.nearClipPlane = originalCameraNearClip;
            gameCamera.allowMSAA = originalAllowMSAA;
            gameCamera.cullingMask = originalCullingMask;
        }

        gameCamera = null;
        originalTargetTexture = null;
        originalCameraStateCaptured = false;
    }

    private void DestroyOutputSystem()
    {
        if (outputCanvas != null)
        {
            Destroy(outputCanvas.gameObject);
            outputCanvas = null;
            outputImage = null;
        }

        if (outputCamera != null)
        {
            Destroy(outputCamera.gameObject);
            outputCamera = null;
        }
    }

    private void DisableRetro(bool restoreScreen)
    {
        RestoreGameCamera();
        RestoreSceneCanvases();

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }

        DestroyOutputSystem();
        useRenderTextureFallback = false;
        resolutionWaitFrames = 0;
        requestedWidth = 0;
        requestedHeight = 0;

        if (restoreScreen && originalScreenCaptured)
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                Screen.SetResolution(originalScreenWidth, originalScreenHeight, originalFullscreenMode);
            originalScreenCaptured = false;
        }
    }

    private void OnDisable()
    {
        DisableRetro(true);
        appliedMode = -1;
        if (activeInstance == this) activeInstance = null;
    }

    private void OnDestroy()
    {
        DisableRetro(true);
    }
}