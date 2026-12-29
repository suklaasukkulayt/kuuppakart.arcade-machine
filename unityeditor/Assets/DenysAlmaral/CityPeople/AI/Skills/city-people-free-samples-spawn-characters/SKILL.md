---
name: city-people-free-samples-spawn-characters
description: "Use this skill whenever the user wants to place or instantiate City People FREE Samples characters, e.g. 'drop in a doctor and a police officer', 'give me three different pedestrians', 'spawn a free NPC at this point' or 'which people come with the sample?'. Covers the ten free prefab paths, connected scene instances and runtime spawning. Do NOT use for autonomous street navigation (see city-people-free-samples-eurocity-crowd) or animation control (see city-people-free-samples-animations-and-tools). When in doubt about a free character request, use this skill and check Prerequisites."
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

# Place characters from City People FREE Samples

Choose from the ten free characters even when both editions are installed. Create connected prefab instances in Edit mode or instantiate a referenced character at runtime.

## When to use this skill

- “Add a doctor and a little boy at the bus stop.”
- “Which character prefabs can I use with the free pack?”
- “Spawn an NPC on my marker at runtime.”

Not for:
- Street navigation and work areas. See `city-people-free-samples-eurocity-crowd`.
- Palette variants. See `city-people-free-samples-customize-palettes`.

## Prerequisites

Use City People FREE Samples 1.4.0 in Unity 2022.3+ with URP or Built-in. Paths below are relative to `Assets/DenysAlmaral/CityPeople/`. Use an editable scene for placement. No crowd scene or character set is required.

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

1. In the Project window locate `Prefabs/professions/Doctor_Male_B.prefab`.
2. Drag it into the active scene’s Hierarchy. Select the new root and set its Transform position to the requested ground point, for example (0, 0, 0) on a flat floor at Y = 0.
3. Confirm a connected instance named `Doctor_Male_B` with an Animator appears in the Hierarchy. Keep changes on the instance.

## Workflows

### Workflow: Place a group from the free roster

**Goal** — Place distinct characters while preserving links to their source prefabs.

**Steps**

1. Choose paths from this table. Append `.prefab` to each exact name. If available, `CharacterSets/FreeSamples.asset` lists the default pedestrian cast in `cast`. A project-wide prefab count also includes props and possibly the full edition.

| Folder under `Prefabs/` | Character names |
|---|---|
| `city/` | `casual_Female_G`, `casual_Male_G` |
| `downtown/` | `casual_Female_K`, `casual_Male_K` |
| `professions/` | `Doctor_Male_B`, `police_Female_A` |
| `construction/` | `worker_Male_constructor_B` |
| `disabilities/` | `prostheticLeg_girl` |
| `elder/` | `elder_Female_A` |
| `little_kids/` | `little_boy_B` |

2. In Edit mode, check that the active scene is the intended destination and that the requested spots are clear. This Editor block places a doctor and an officer two units apart on a flat floor. Run once per requested pair.

```csharp
{
    const string dir = "Assets/DenysAlmaral/CityPeople/Prefabs/professions/";
    var doctor = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(dir + "Doctor_Male_B.prefab");
    var officer = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(dir + "police_Female_A.prefab");
    if (!doctor || !officer)
        UnityEngine.Debug.LogError("Check the Free Samples doctor and police prefab paths before placing either.");
    else
    {
        var sources = new[] { doctor, officer };
        for (int i = 0; i < sources.Length; i++)
        {
            var person = (UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(sources[i]);
            UnityEditor.Undo.RegisterCreatedObjectUndo(person, "Place Free Samples character");
            person.transform.position = new UnityEngine.Vector3(2f * i, 0f, 0f);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(person.transform);
            UnityEngine.Debug.Log(UnityEditor.PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(person), person);
        }
    }
}
```

3. Check the two paths in the Console and inspect their positions. Adjust Y for actual terrain. Save the scene if requested.

**Expected result** — Two separate roots appear at X = 0 and X = 2 with the original prefab links intact.

### Workflow: Spawn at a runtime marker

**Goal** — Spawn one character at a marker without using Editor APIs in a player.

**Steps**

1. Create `FreeSampleSpawner.cs` in the game’s own scripts folder with the following component.

```csharp
public sealed class FreeSampleSpawner : UnityEngine.MonoBehaviour
{
    [UnityEngine.SerializeField] private UnityEngine.GameObject person;

    private void Start()
    {
        if (!person)
        {
            UnityEngine.Debug.LogError("Assign a Free Samples character prefab to Person.", this);
            return;
        }
        UnityEngine.Object.Instantiate(person, transform.position, transform.rotation);
    }
}
```

2. Attach it to an empty marker, orient the marker and drag a prefab from the table into **Person**. Use a Project asset so the player build carries the reference.
3. Enter Play mode and inspect the spawned root immediately after startup.

**Expected result** — One clone appears per enabled marker at its startup pose. Exiting Play mode removes the runtime clone.

## Verification

- In Edit mode check `UnityEditor.PrefabUtility.GetPrefabInstanceStatus` for `Connected` and compare each source path with the table.
- At runtime check the added root count, starting position and root `UnityEngine.Animator`. Count roots once, excluding child meshes and props.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `UnityEditor.PrefabUtility.InstantiatePrefab` | Editor method | Creates a connected instance. |
| `UnityEngine.Object.Instantiate` | Runtime method | Creates a clone at the specified pose. |
| `CityPeople.CharacterSet.cast` | Optional asset field | Lists pedestrian entries with a `prefab` reference in the crowd demo. |

## Common issues

- **The search returns tools and scenery.** Restrict it to the listed character paths. Do not use every prefab under `Prefabs/` as a person.
- **A sample is missing.** Report the exact missing path and check the import. A similarly named Mega-Pack character may be absent on the customer’s machine.
- **The character dances or gets an extra collider.** Check `AutoPlayAnimations` on `CityPeople.CityPeople` before Play. See `city-people-free-samples-animations-and-tools`.

## Boundaries

Placing a model supplies no route or destination. The worker’s automatic tool cycle is configured on demo instances. Use the animation skill to reproduce it. If a requested role is absent from the table, state that limitation before proposing a substitute.
