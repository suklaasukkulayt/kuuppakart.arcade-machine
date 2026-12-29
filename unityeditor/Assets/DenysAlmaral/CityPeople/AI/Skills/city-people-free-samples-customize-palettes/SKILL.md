---
name: city-people-free-samples-customize-palettes
description: "Use this skill whenever the user wants to customize City People FREE Samples colors, e.g. 'change this doctor’s clothes', 'give each copy a different skin tone', 'swap colors while playing' or 'why did SetPalette do nothing?'. Covers PaletteOverride, runtime SetPalette, custom material naming and renderer checks. Do NOT use for pink shader fixes (see city-people-free-samples-setup-and-overview) or managed crowd setup (see city-people-free-samples-eurocity-crowd). When in doubt about sample palette changes, use this skill and verify the target in Prerequisites."
metadata:
  asset: "City People FREE Samples"
  publisher: "Denys Almaral"
  asset-version: "1.4.0"
  skill-version: "1.0.0"
  unity: "2022.3+"
  render-pipelines: "URP, Built-in"
  category: "3d/characters"
  asset-store-url: "https://assetstore.unity.com/packages/3d/characters/city-people-free-samples-260446"
  support-url: "https://github.com/piXelicidio/Chat/discussions/2"
  last-verified: "2026-12-23"
---

# Change colors in City People FREE Samples

Give individual characters different looks using the supplied palette materials. A palette maps several regions, including skin, hair and clothing, through the character’s UVs.

## When to use this skill

- “Give these two doctors different outfits.”
- “Switch to another palette during play.”
- “My custom palette loads but the model stays the same.”

Not for:
- Fixing broken shaders. See `city-people-free-samples-setup-and-overview`.
- Adding models. See `city-people-free-samples-spawn-characters`.

## Prerequisites

Use City People FREE Samples 1.4.0 in Unity 2022.3+ with URP or Built-in. Paths below are relative to `Assets/DenysAlmaral/CityPeople/`. For scripted changes, choose an active target with a `CityPeople.CityPeople` component and assigned first materials on its renderers.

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

1. In Edit mode place `Prefabs/professions/Doctor_Male_B.prefab` in a test scene. Select the root and locate **City People > Palette Override**.
2. Drag `Materials/people_pal_s1.mat` into the field on that instance. Leave other instances and the original prefab unchanged.
3. Enter Play mode. Expect `CurrentPaletteName` to be `people_pal_s1` and the doctor’s eligible renderers to use that material. The override is applied in `Awake`.

## Workflows

### Workflow: Give copies distinct palettes

**Goal** — Change colors on individual instances without modifying shared material assets.

**Steps**

1. Locate the imported `people_pal*.mat` assets under `Materials/`. Confirm each selected material uses a shader compatible with the active pipeline.
2. On two doctor instances assign `people_pal_s1.mat` and `people_pal_s2.mat` respectively to **Palette Override**. Leave the field empty on a third copy to preserve its defaults.
3. For a custom variant, duplicate a working material in a user-owned folder, name it `people_pal_custom` and assign a matching palette texture using the same UV layout. See `Documentation/images/PaletteTextures.png`. Assign the duplicate to the desired instance only.

**Expected result** — Each override takes effect at startup. The original prefab and materials retain their original references.

### Workflow: Switch a palette at runtime

**Goal** — Change an active character after it has collected its renderers.

**Steps**

1. Use this Editor block in Play mode with the active doctor root selected after the first frame. For a player build, pass a serialized material reference to `SetPalette` from game code after the target’s `Awake`.

```csharp
{
    var root = UnityEditor.Selection.activeGameObject;
    var person = root ? root.GetComponent<CityPeople.CityPeople>() : null;
    var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(
        "Assets/DenysAlmaral/CityPeople/Materials/people_pal_s2.mat");
    if (!UnityEngine.Application.isPlaying || !person || !person.gameObject.activeInHierarchy)
        UnityEngine.Debug.LogError("Select the active City People character root in Play mode.");
    else if (!mat || !mat.name.StartsWith(CityPeople.CityPeople.people_pal_prefix, System.StringComparison.Ordinal))
        UnityEngine.Debug.LogError("Choose a material whose name starts with people_pal.");
    else
    {
        person.SetPalette(mat);
        int matches = 0;
        foreach (var renderer in person.GetComponentsInChildren<UnityEngine.Renderer>())
            if (renderer.sharedMaterial == mat) matches++;
        UnityEngine.Debug.Log("Palette: " + person.CurrentPaletteName + ", matching renderers: " + matches);
    }
}
```

2. Verify the renderer results below. To keep a selection across Play sessions set **Palette Override** in Edit mode.

**Expected result** — The doctor reports `people_pal_s2` and at least one matching renderer. The temporary runtime change ends when Play stops.

## Verification

- Before changing palettes, record the active renderers whose first shared material name starts with `people_pal`. After the change, compare those slots to the selected material reference.
- Check that unrelated renderer slots and other characters keep their original materials. `CurrentPaletteName` alone can change even when no renderer was eligible.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `CityPeople.CityPeople.PaletteOverride` | Private serialized field | Optional material applied during `Awake`. Use the Inspector or a serialized property. |
| `CityPeople.CityPeople.SetPalette(UnityEngine.Material)` | Public method | Assigns the material to the cached renderers. |
| `CityPeople.CityPeople.CurrentPaletteName` | Read-only public property | Reports the initial or last accepted material name. |
| `CityPeople.CityPeople.people_pal_prefix` | Constant | Exact lowercase prefix `people_pal`. |

## Common issues

- **The Console suggests `palete_pal`.** The warning has a typo. The implementation checks `people_pal`. Validate with `StartsWith` before calling, since a name shorter than the prefix can cause a range error.
- **The name changes but the model does not.** Check that the renderer was active and had an assigned first material beginning with `people_pal` when `Awake` ran. Fix the original assignment and restart Play.
- **No City People component.** Some models have only an Animator. For a static change, replace just the matching material slots on that scene instance. Adding the component also enables random playback by default.

## Boundaries

A single palette can change several body regions. For a targeted edit, change only the desired regions on a copy of the texture. EuroCity assigns colors during spawning through `CityCrowd.palettes` and `CrowdModel.keepPrefabMaterials`. Use `city-people-free-samples-eurocity-crowd` for that workflow.
