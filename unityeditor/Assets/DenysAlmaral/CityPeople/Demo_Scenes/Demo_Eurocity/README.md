# EuroCity Crowd

Open `Demo_Scenes/Demo_Eurocity_Crowd.unity`, press **Play** and focus the Game view. Press **H** for controls.

## Camera

| Action | Controls |
| --- | --- |
| Move | WASD, Q/E down or up in Fly, Shift faster, Ctrl slower |
| Frame the shot | Right drag to look, wheel to change field of view, M for smoothing |
| Switch modes | F for Fly or Walk, click a person to follow, Esc to release, R to reset |
| Follow | Right drag or A/D to orbit, W/S for distance, Q/E for framing height |
| Isolate a subject | I hides other people in Follow. G toggles gray scenery. |

Both Unity input systems work. With Both enabled, the camera prefers the new Input System when installed. Legacy look uses `Mouse X` and `Mouse Y` at the default sensitivity of 0.1.

## Crowd

Stop Play and select **City Crowd**. **Population** includes staff. **Seed** repeats the initial choices, though paths can vary during playback.

**Character Set** starts with `CharacterSets/FreeSamples.asset`. If Mega-Pack is installed, assign `CharacterSets/MegaPack.asset` and save the scene. To customize either set, duplicate it, edit the cast and staff lists, then assign the copy.

Enable Scene view Gizmos and edit the child areas. Keep the street and crowd roots in place.

- **Pause (cyan)** controls where people stop, for how long and how many at once.
- **Work (yellow)** assigns staff by role and capacity.
- **Exclude (red)** blocks navigation. Leave a route around it and keep work areas clear.

## Player builds

Editor Play rebuilds navigation each time. Players build it at startup if **Baked Street** is empty. To precompute it, stop Play, choose **Bake street for player build** from the City Crowd component menu and save the scene. Repeat after changing street colliders or exclusions.
