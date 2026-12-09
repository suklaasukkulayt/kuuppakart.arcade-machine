using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class MinimapFogBypass : MonoBehaviour
{
    private Camera targetCamera;
    private bool originalFog;
    private bool fogTemporarilyDisabled;

    private void Awake()
    {
        targetCamera = GetComponent<Camera>();
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeginCameraRendering;
        RenderPipelineManager.endCameraRendering += EndCameraRendering;
    }

    private void BeginCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (camera != targetCamera || fogTemporarilyDisabled)
            return;

        originalFog = RenderSettings.fog;
        RenderSettings.fog = false;
        fogTemporarilyDisabled = true;
    }

    private void EndCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (camera == targetCamera)
            RestoreFog();
    }

    private void RestoreFog()
    {
        if (!fogTemporarilyDisabled)
            return;

        RenderSettings.fog = originalFog;
        fogTemporarilyDisabled = false;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCameraRendering;
        RenderPipelineManager.endCameraRendering -= EndCameraRendering;
        RestoreFog();
    }
}