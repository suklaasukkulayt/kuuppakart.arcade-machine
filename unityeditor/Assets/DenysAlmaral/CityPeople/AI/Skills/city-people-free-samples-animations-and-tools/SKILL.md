---
name: city-people-free-samples-animations-and-tools
description: "Use this skill whenever the user wants to control City People FREE Samples animations, e.g. 'stop my doctor dancing', 'make him walk', 'where did this capsule come from?' or 'make the worker switch tools like the demo'. Covers autoplay, Animator states, the sample worker and ToolConfigDemo. Do NOT use for pedestrian routes (see city-people-free-samples-eurocity-crowd) or character placement (see city-people-free-samples-spawn-characters). When in doubt about sample animation behavior, use this skill and check Prerequisites."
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

# Control animations and tools in City People FREE Samples

Choose who drives a character’s Animator. Use the doctor to test a fixed walk state, or reproduce the construction worker’s tool cycle from the free demos.

## When to use this skill

- “Stop the random dances without losing palette control.”
- “Play a walking animation on the doctor.”
- “My worker has no tools after I drag him into the scene.”

Not for:
- Choosing palettes. See `city-people-free-samples-customize-palettes`.
- Moving a street crowd. See `city-people-free-samples-eurocity-crowd`.

## Prerequisites

Use City People FREE Samples 1.4.0 in Unity 2022.3+ with URP or Built-in. Paths below are relative to `Assets/DenysAlmaral/CityPeople/`. Use an ordinary scene instance with a valid root Animator and assigned controller. The tool workflow also needs the construction config and worker rig.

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

1. Place `Prefabs/professions/Doctor_Male_B.prefab` in an editable scene. On the root verify that the Animator has an Avatar and `Animations/City M Animator.controller` assigned.
2. Before Play, clear **Auto Play Animations** on **City People**. Leave the component enabled to keep palette support.
3. Enter Play mode for more than 20 seconds. The component now skips its initial clip choice, repeating shuffle and click capsule. The Animator can still play its default state.

## Workflows

### Workflow: Keep the doctor in a walk state

**Goal** — Play a known walk on this instance without editing the shared controller.

**Steps**

1. Use the Quick start settings. To persist the choice, create `SampleDoctorWalk.cs` in the game’s scripts folder and attach it to that doctor’s root.

```csharp
public sealed class SampleDoctorWalk : UnityEngine.MonoBehaviour
{
    private void Start()
    {
        var animator = GetComponent<UnityEngine.Animator>();
        int walk = UnityEngine.Animator.StringToHash("Base Layer.locom_m_basicWalk_30f");
        if (!animator || !animator.runtimeAnimatorController || !animator.HasState(0, walk))
        {
            UnityEngine.Debug.LogError("The doctor needs the City M Animator walk state.", this);
            return;
        }
        animator.Play(walk, 0, 0f);
    }
}
```

2. Enter Play mode. After the Animator evaluates, check the state in the Animator window or compare `GetCurrentAnimatorStateInfo(0).fullPathHash` with the walk hash.
3. For a different prefab, inspect its own controller for the exact state and layer. To request a random clip instead, use `CityPeople.CityPeople.PlayAnyClip()` only after its `Start` has cached a valid controller’s clips.

**Expected result** — The doctor enters `locom_m_basicWalk_30f`. Other instances retain their controllers and settings.

### Workflow: Reproduce the worker’s tool cycle

**Goal** — Swap a tool prop together with its matching animation.

**Steps**

1. Place `Prefabs/construction/worker_Male_constructor_B.prefab`. Confirm the root Animator uses `Animations/construction.controller` and the hierarchy contains `bip Xtra_tool`. The Showcase and IsoCity scenes add the swap component to their worker instances.
2. On a fresh worker root add one `CityPeople.SwapAndToolController`. If adapting a demo instance, reuse its existing component. Disable any competing random playback before Play.
3. Assign `Demo_Scenes/Scripts-construction/ToolConfigDemo.asset` to **Tool Config**. Set **Swap State** to `swap`, **Attach Point Name** to `bip Xtra_tool` and **Tool Duration** to `5`. Configure these before `Awake`.
4. Enter Play. Inspect the attachment during a work state. The script chooses a random non-swap entry, attaches its prefab during the swap and plays the corresponding state. Its work wait is twice **Tool Duration**, or 10 scaled seconds by default, plus separate swap time.
5. For a restricted choice, duplicate the config into a user-owned folder and retain the desired entries with their prefab references. For example, keep only `drillUse` and `hammerUse`. Assign the copy to this instance and restart Play.

**Expected result** — After the swap, one spawned tool is attached and its entry matches the Animator state. A random selection can repeat.

## Verification

- Compare the doctor’s root `UnityEngine.CapsuleCollider` count before and after startup. With autoplay off the package should add zero. Existing colliders stay intact.
- For the worker, inspect the attachment after the swap and compare the layer-zero state to the assigned config. The supplied entries are `drillUse`, `hammerUse`, `handsawUse`, `pipewrenchUse`, `screwdriverUse` and `wrenchUse`.
- Check the Console for missing states, attachment warnings or null references.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `CityPeople.CityPeople.AutoPlayAnimations` | Private serialized bool | Defaults to true. In `Start` enables a random initial clip, a 15–20 second shuffle interval and a click collider. |
| `CityPeople.CityPeople.PlayAnyClip()` | Public method | Crossfades to a random clip by name at a random time offset. |
| `CityPeople.SwapAndToolController.toolConfig` | Public field | Supplies the tool mappings read in `Awake`. |
| `CityPeople.ToolConfig.entries` | List | Maps each `clipName` to a tool `prefab`. |

## Common issues

- **The walk changes after a delay.** Turn off autoplay before entering Play. Changing the bool after startup does not cancel a running shuffle coroutine.
- **The Animator has no controller.** Assign one before startup. The demo component reads the controller’s clips even when autoplay is off.
- **The worker animates empty-handed.** Check the attachment spelling and the selected entry’s prefab. A config needs at least one non-swap entry and matching controller states.
- **An extra capsule appears.** Autoplay adds a click collider even when a collider already exists. Turn off autoplay and keep any game-owned collider.

## Boundaries

Playing a walk state does not plan a route. The tool cycle chooses randomly and does not guarantee alternating tools. EuroCity takes control of spawned actors’ animation and disables their demo component.
