---
name: city-people-free-samples-setup-and-overview
description: "Use this skill whenever the user asks to install, verify or troubleshoot City People FREE Samples, e.g. 'is the free pack installed?', 'my people are pink', 'which demo shows the characters?' or 'switch back to URP'. Covers identifying the Free edition, demo selection, material patches and input checks. Do NOT use for placing individual people (see city-people-free-samples-spawn-characters) or tuning street crowds (see city-people-free-samples-eurocity-crowd). When in doubt about a Free Samples setup request, use this skill and confirm the edition in Prerequisites."
metadata:
  asset: "City People FREE Samples"
  publisher: "Denys Almaral"
  asset-version: "1.4.0"
  skill-version: "1.0.1"
  unity: "2022.3+"
  render-pipelines: "URP, Built-in"
  category: "3d/characters"
  asset-store-url: "https://assetstore.unity.com/packages/3d/characters/city-people-free-samples-260446"
  support-url: "https://github.com/piXelicidio/Chat/discussions/2"
  last-verified: "2026-12-24"
---

# Set up City People FREE Samples

Identify the installed demos, open the character showcase and match the sample materials to the project’s render pipeline. Use the index below to route follow-up tasks.

## When to use this skill

- “Show me what came with the free download.”
- “The characters are magenta in my Built-in project.”
- “The camera doesn’t respond in the demo.”

Not for:
- Changing clothes or skin tones. See `city-people-free-samples-customize-palettes`.
- Controlling animation playback. See `city-people-free-samples-animations-and-tools`.

## Prerequisites

Use City People FREE Samples 1.4.0 in Unity 2022.3+ with URP or Built-in. Paths below are relative to `Assets/DenysAlmaral/CityPeople/`. Showcase uses Unity UI. Check the Console for unresolved assembly references before opening demos.

Run this as a C# block in the Unity Editor. The two editions share a folder, so check a Free Samples scene.

```csharp
{
    const string root = "Assets/DenysAlmaral/CityPeople/";
    var showcase = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(
        root + "Demo_Scenes/Demo_free-samples_Showcase.unity");
    UnityEngine.Debug.Log("Free Samples Showcase installed: " + (showcase != null));
}
```

If the scene is missing, report the missing path and ask the user to check the [Free Samples import](https://assetstore.unity.com/packages/3d/characters/city-people-free-samples-260446) before continuing. A shared `CityPeople` directory alone cannot confirm the edition.

## Quick start

1. Run the check above. Confirm that the Console reports `Free Samples Showcase installed: True`.
2. Save any unsaved scene work before switching scenes. Double-click `Demo_Scenes/Demo_free-samples_Showcase.unity` in the Project window.
3. Enter Play mode, focus the Game view and press D or Right Arrow from the first view. Expect the camera to move to the next character. Exit Play mode before editing assets.

## Workflows

### Workflow: Choose the right demo and skill

**Goal** — Find the smallest example that answers the request.

**Steps**

1. Open `Demo_Scenes/Demo_free-samples_Showcase.unity` for individual models or `Demo_Scenes/Demo_free-samples_IsoCity.unity` for the arranged city scene. In Showcase, A and D or the arrow keys step between views.
2. For moving pedestrians, check for `Demo_Scenes/Demo_Eurocity_Crowd.unity` first. Some 1.4.0 imports have only the two original demos.
3. Use the matching skill for changes.

| Skill | Task |
|---|---|
| `city-people-free-samples-spawn-characters` | Place individual sample prefabs or spawn a group. |
| `city-people-free-samples-customize-palettes` | Change a character’s colors without editing the shared material. |
| `city-people-free-samples-animations-and-tools` | Stop random playback, select a walk or cycle construction tools. |
| `city-people-free-samples-eurocity-crowd` | Set up the optional street crowd, staffing and navigation. |

**Expected result** — The active scene matches the requested example. A missing optional demo is reported separately from a missing package.

### Workflow: Correct a material pipeline mismatch

**Goal** — Restore working character shaders while keeping the project’s active pipeline.

**Steps**

1. Check the active pipeline and an original character material in the Editor.

```csharp
{
    var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
    var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(
        "Assets/DenysAlmaral/CityPeople/Materials/people_pal.mat");
    UnityEngine.Debug.Log(pipeline == null ? "Built-in" : pipeline.GetType().FullName);
    if (mat == null || mat.shader == null) UnityEngine.Debug.LogError("Missing people_pal material or shader");
    else UnityEngine.Debug.Log(mat.shader.name + " supported=" + mat.shader.isSupported);
}
```

2. If the shader already matches, check the affected renderer’s material and Console shader errors first. The default materials target URP. For HDRP or another custom pipeline, stop and explain the support boundary.
3. Preserve any local edits to files the patch replaces. In `URP&Built-in/` double-click `convert-to-BUILT-IN.unitypackage` for Built-in or `convert-to-URP.unitypackage` for URP. Review the import list for shared assets, then import the intended replacements.
4. Repeat the check and inspect a character in the active demo. Check any remaining pink environment materials separately.

**Expected result** — The active pipeline stays unchanged. The character material has a supported shader appropriate for that pipeline.

## Verification

- Compare `UnityEngine.SceneManagement.SceneManager.GetActiveScene().path` with the selected demo path.
- Confirm the character material resolves, its shader is supported and its name is not `Hidden/InternalErrorShader`. Check the Console for missing references or shader errors.
- Check that `Documentation/ReadMe-free-samples.md` is available for the original demos and palette guide.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `UnityEditor.AssetDatabase.LoadAssetAtPath<T>` | Editor method | Checks the exact demo or material path. |
| `UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline` | Static property | Reports the active pipeline, including quality overrides. Null means Built-in. |
| `CityPeople.DemoCamera` | Component | Accepts keyboard and mouse input in Showcase. |

## Common issues

- **Only Mega-Pack demos appear.** The common folder also exists in Mega-Pack. Check the Free Samples scene path above.
- **Showcase keys do nothing.** Focus the Game view and try the opposite direction at the end of the camera list. Check `DemoCamera` and the input backend. Its keyboard branches support the enabled Input System with the package present or the legacy input manager.
- **Only the EuroCity camera fails.** Focus the Game view and check the Console. The camera supports either the legacy Input Manager or the new Input System with a keyboard and mouse. For legacy mouse look, check the `Mouse X` and `Mouse Y` axes.

## Boundaries

The supplied patches convert package assets between Built-in and URP. They do not switch project pipelines or provide an HDRP conversion. A shared installation may contain additional Mega-Pack assets. Use the Free Samples prefabs and demo paths for Free-only work.
