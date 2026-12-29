---
name: city-people-free-samples-eurocity-crowd
description: "Use this skill whenever the user wants to run or adjust the optional City People FREE Samples EuroCity crowd, e.g. 'put 40 pedestrians on this street', 'why is nobody at the café?', 'change the crowd colors' or 'bake the street for a build'. Covers checking demo availability, CityCrowd population, staff, palettes and navigation. Do NOT use for standalone prefab placement (see city-people-free-samples-spawn-characters) or the original IsoCity demo (see city-people-free-samples-setup-and-overview). When in doubt about EuroCity, use this skill and confirm the demo in Prerequisites."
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

# Configure the EuroCity crowd in City People FREE Samples

Adjust the pedestrian simulation on the supplied EuroCity street. Check the scene and character set before referring to EuroCity types because some Free Samples imports contain only Showcase and IsoCity.

## When to use this skill

- “Run the moving crowd demo with fewer people.”
- “How do I change who works in the restaurant?”
- “Why is street navigation different in my build?”

Not for:
- Spawning standalone characters. See `city-people-free-samples-spawn-characters`.
- Changing a single doctor’s palette. See `city-people-free-samples-customize-palettes`.

## Prerequisites

Use City People FREE Samples 1.4.0 in Unity 2022.3+ with URP or Built-in. Paths below are relative to `Assets/DenysAlmaral/CityPeople/`. The demo camera uses a keyboard and mouse. It supports the legacy Input Manager and the new Input System. When both are enabled, it uses the new Input System if installed.

Run this as a C# block in the Unity Editor. The two editions share a folder, so check a Free Samples scene.

```csharp
{
    const string root = "Assets/DenysAlmaral/CityPeople/";
    var showcase = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(
        root + "Demo_Scenes/Demo_free-samples_Showcase.unity");
    UnityEngine.Debug.Log("Free Samples Showcase installed: " + (showcase != null));
    var demo = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(
        root + "Demo_Scenes/Demo_Eurocity_Crowd.unity");
    var set = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.ScriptableObject>(
        root + "CharacterSets/FreeSamples.asset");
    UnityEngine.Debug.Log($"EuroCity scene: {demo != null}, FreeSamples set: {set != null}");
}
```

If the scene is missing, report the missing path and ask the user to check the [Free Samples import](https://assetstore.unity.com/packages/3d/characters/city-people-free-samples-260446) before continuing. A shared `CityPeople` directory alone cannot confirm the edition.

If either EuroCity check is false, stop this workflow. Report which asset is absent. Offer `Demo_Scenes/Demo_free-samples_IsoCity.unity` for a staged city view. Do not assume an older import provides the simulation.

## Quick start

1. Save open work. Open `Demo_Scenes/Demo_Eurocity_Crowd.unity`, then save a working copy under a new scene name outside the package before editing.
2. Find **City Crowd** in the Inspector. Check **Character Set** points to `CharacterSets/FreeSamples.asset` and that **Street**, **Male**, **Female** and all **Palettes** entries are assigned.
3. In Edit mode set **Population** to 40. Keep **Seed** at 483 for the stock example. Enter Play and let startup finish.
4. Expect 40 actors total, including six workers with the original three Work areas. Press H in the Game view to toggle camera help.

## Workflows

### Workflow: Balance pedestrians and staff

**Goal** — Set the number of people on the street and choose the workers without changing other scenes.

**Steps**

1. Inspect active, enabled `EuroCity.ActivityArea` children of the crowd. Sum **Capacity** for **Work** areas only. The stock café, restaurant and construction areas each request two. To get 40 ordinary pedestrians plus those six workers, set **Population** to 46.
2. To change staff, duplicate `CharacterSets/FreeSamples.asset` into a user-owned folder and assign the duplicate to **Character Set**. Keep **Cast** populated. For each area’s **Staff Role**, edit the matching **Cafe Staff**, **Restaurant Staff** or **Construction Crew** list. Copy complete model entries so their motion profiles stay valid.
3. Put entries in assignment order. Each work area cycles through its staff list if capacity exceeds the number of models. The remaining population draws from the shuffled cast, using each entry before repeating.
4. To change clothing variety, edit **Palettes** on the crowd instance. Keep at least one valid palette and no empty entries. Enable **Keep Prefab Materials** on any model entry whose original materials should be preserved. Update staff and cast entries separately.
5. Restart Play after changes. Check the total and confirm that staff appear in their work areas.

**Expected result** — Workers occupy their assigned areas. The remaining slots are pedestrians. The source character set stays unchanged.

### Workflow: Refresh navigation for a player build

**Goal** — Use the edited street in a build without relying on stale navigation data.

**Steps**

1. Stop Play. Save the working scene with its own name. Verify **Street** points to the street hierarchy, including paving colliders, and inspect **Exclude** areas. Editor Play rebuilds navigation from the current geometry each time.
2. For an optional prebuilt mesh, open the **City Crowd** component context menu and choose **Bake street for player build**. This writes or updates `<scene-name>_Navigation.asset` beside the saved scene.
3. Confirm **Baked Street** references that asset and save the scene again. Re-bake after geometry or exclusion changes. To generate navigation at player startup instead, clear **Baked Street** and save.

**Expected result** — A player uses the assigned data when present. An empty field requests a startup bake. Editor Play alone cannot prove a saved bake is current.

## Verification

After startup, select the GameObject with **City Crowd** and run this Editor block in Play mode with the EuroCity scripts installed.

```csharp
{
    var selected = UnityEditor.Selection.activeGameObject;
    var crowd = selected ? selected.GetComponent<EuroCity.CityCrowd>() : null;
    if (!UnityEngine.Application.isPlaying || !crowd)
        UnityEngine.Debug.LogError("Select City Crowd in Play mode.");
    else
    {
        var agents = crowd.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>();
        int bound = 0;
        foreach (var agent in agents)
            if (agent.isActiveAndEnabled && agent.isOnNavMesh) bound++;
        UnityEngine.Debug.Log($"Crowd enabled={crowd.enabled}, total={agents.Length}, on mesh={bound}, requested={crowd.population}");
    }
}
```

Expect `enabled=True` with both counts equal to the requested population. For a bake, check the asset path and saved scene reference separately.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `EuroCity.CityCrowd.population` | Integer field | Total including workers, default 120. |
| `EuroCity.CityCrowd.seed` | Integer field | Initializes crowd random selection, default 483. |
| `EuroCity.CityCrowd.initialPauseFraction` | Float field | Requests an initial paused fraction of the non-worker population, default 0.26. |
| `EuroCity.ActivityArea.kind` | Enum field | Selects Pause, Work or Exclude. |
| `CityPeople.CharacterSet` | ScriptableObject | Holds the cast and role-specific staff lists. |

## Common issues

- **Staff count exceeds population.** Increase the total or reduce active Work capacities. Pause area capacities do not count toward the minimum.
- **Wrong motion profile.** Restore the original entry. Male and Female use the crowd controllers’ `Base Layer.Walk`. Dedicated keeps its own controller and needs `Base Layer.forward` plus a recognized forward speed.
- **The street cannot be built or actors cannot bind.** Check the Street reference and enabled non-trigger paving colliders near Y = 0. Check exclusions and reduce density if placement fails partway through.
- **Camera input fails.** Focus the Game view and check Active Input Handling, both devices, the camera’s crowd reference and its gray material. Legacy mouse look expects `Mouse X` and `Mouse Y` with sensitivity 0.1.

## Boundaries

This simulation samples the supplied street’s coordinates and flat paving. Arbitrary scenes need their own placement and navigation logic. The crowd disables the sample autoplay component and drives its own motion. A work area alone does not add the standalone worker’s tool cycle.
