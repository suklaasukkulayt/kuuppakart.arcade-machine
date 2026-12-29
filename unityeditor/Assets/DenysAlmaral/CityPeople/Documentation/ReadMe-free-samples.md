![EuroCity street scene](images/euroCity_freeSamples03_820p.png)

# City People FREE Samples

Try ten animated characters from [City People Mega-Pack](https://assetstore.unity.com/packages/3d/characters/city-people-mega-pack-203329) in three Unity scenes. Free Samples includes the EuroCity street, its props and a crowd that reuses the ten models with different palettes.

[Quick start](#quick-start) · [EuroCity](#eurocity-crowd) · [AI skills](#ai-skills) · [Animations](#animations) · [Palettes](#palettes) · [Support](#support)

## Quick start

1. Import **City People FREE Samples**. All paths below start at `Assets/DenysAlmaral/CityPeople/`.
2. **URP** is the default. For **Built-in**, open `URP&Built-in` and double-click `convert-to-BUILT-IN.unitypackage`. Confirm the import to replace the pink materials. To return to URP, import `convert-to-URP.unitypackage`. HDRP requires manual material and lighting adjustments.
3. Open a scene in `Demo_Scenes` and press **Play**. To use a character in your own scene, drag it from `Prefabs` into the Hierarchy.

### Demo scenes

- **Showcase** — Open `Demo_free-samples_Showcase.unity`. Use A/D or the arrow keys to switch views. Click a character to cycle palettes.
- **IsoCity** — Open `Demo_free-samples_IsoCity.unity` for an isometric city scene.
- **EuroCity** — Open `Demo_Eurocity_Crowd.unity` to follow moving pedestrians.

## EuroCity Crowd

Open `Demo_Scenes/Demo_Eurocity_Crowd.unity` and press **Play**. The default population of 120 includes café, restaurant and construction staff. Stop Play and change **Population** on **City Crowd** to adjust the total.

Focus the Game view. Use **WASD** to move, right drag to look around and click a pedestrian to follow. Press **Esc** to release or **H** for the full controls.

The camera uses a keyboard and mouse. It supports the legacy Input Manager and the new Input System. With **Both** enabled, it prefers the new Input System when installed.

### Switch to the Mega-Pack cast

Install Mega-Pack in the same project. Stop Play, select **City Crowd**, then assign `CharacterSets/MegaPack.asset` to **Character Set**. Save the scene. Assign `CharacterSets/FreeSamples.asset` to switch back.

See the [crowd guide](../Demo_Scenes/Demo_Eurocity/README.md) for staff, navigation and camera settings. For placement dimensions and clearances, see the [EuroCity prefab guide](../Prefabs/EuroCity/README.md).

## AI skills

Version 1.4.1 includes five optional skills for setup, character placement, palettes, animations and crowd configuration. Point your assistant to the [FREE Samples setup guide](../AI/Skills/city-people-free-samples-setup-and-overview/SKILL.md) in `AI/Skills`.

Try asking it to set up a EuroCity crowd of 40 people including staff.

### Earlier additions in 1.4.0

Free Samples gained a construction worker, a character with a prosthetic leg, tools and matching animations, a Christmas hat and patches for both render pipelines.

## Animations

Standard clips include six walks, four runs, six idles, five dances and a warm-up.

The **CityPeople** component demonstrates animation playback and palette changes. **SwapAndToolController** plays the swap animation, attaches a new tool and starts the matching action. The six tools are a drill, hammer, handsaw, pipe wrench, screwdriver and wrench.

## Palettes

![Character texture palettes](images/PaletteTextures.png)

Character UVs map skin, hair, clothing and light or dark details to fixed regions. To recolor one character, assign a different `people_pal` material to **Palette Override** on its **CityPeople** component before pressing Play. Other characters keep their original materials.

For finer control over individual surfaces, use [DA Poly Paint](https://assetstore.unity.com/packages/tools/painting/da-polypaint-low-poly-customizer-251157) to edit the model’s UVs.

## Support

[denys.almaral@gmail.com](mailto:denys.almaral@gmail.com) · [DenysAlmaral.com](https://denysalmaral.com) · [GitHub Discussions](https://github.com/piXelicidio/Chat/discussions/2)
