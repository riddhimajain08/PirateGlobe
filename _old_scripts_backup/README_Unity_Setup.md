# Pirate Globe Prototype — Unity C# conversion

This is a Unity-ready C# gameplay foundation based on the supplied HTML/Three.js prototype.

## Recommended Unity version
Unity 2022.3 LTS or newer. The scripts use the built-in `Input` API and can be adapted to the new Input System.

## Included scripts
- `PirateGlobeGameManager.cs` — sea/island state, capture, wanted, hull and respawn.
- `GlobeWorld.cs` — procedural spherical ocean and island placement.
- `IslandSite.cs` — island identity and capture flag.
- `ShipController.cs` — spherical navigation, steering, collision and island interaction.
- `ShipCombat.cs` / `DamageableShip.cs` — cannon firing and target damage.
- `MarineAI.cs` — patrol/chase behavior and pursuit.
- `IslandExplorer.cs` / `IslandBoss.cs` — island movement and boss encounter.
- `IslandEnvironmentGenerator.cs` — palm and ruin dressing.
- `DayNightWeather.cs` — day/night, fog and rain controls.
- `ShipCameraController.cs` — five camera offsets.
- `PirateHUD.cs` — optional TextMeshPro HUD.

## Quick scene setup
1. Create a new 3D Unity project.
2. Create an empty GameObject named `GameManager`; add `PirateGlobeGameManager`.
3. Create an empty GameObject named `World`; add `GlobeWorld`.
4. Create a ship GameObject at the origin; add `ShipController`, `ShipCombat`, and `ShipCameraController`.
   - Assign the `World` reference on `ShipController`.
   - Assign the ship visual/target and main camera references.
   - Add a child transform at the cannon muzzle and assign it to `ShipCombat`.
5. Create an island exploration GameObject; add `IslandExplorer`; assign a player Transform and camera.
6. Create a boss GameObject; add `IslandBoss`; assign it to `IslandExplorer`.
7. Assign `Ship`, `Globe`, and `Explorer` references on `PirateGlobeGameManager`.
8. Add `DayNightWeather` to an environment object. Assign a directional light and optional rain Particle System.
9. Create a Canvas for the HUD. Add TextMeshPro labels and sliders, then assign them to `PirateHUD`.
10. Add marine ship prefabs with `MarineAI` and `DamageableShip`. Assign their player target or let the AI find the ship.

## Controls
- W / Up: sail forward
- S / Down: reverse
- A / Left and D / Right: steer
- Space: fire cannons
- E: enter nearby island / leave from dock
- F: attack island boss
- C or V: cycle camera

## Important conversion notes
- The original file uses Three.js geometry, GLSL shaders, browser DOM HUD, and browser pointer events. These are not directly portable to Unity C#. This project replaces them with Unity meshes, materials, MonoBehaviours, Physics raycasts, Canvas UI, Light, fog and Particle Systems.
- The globe/island generation and core sailing loop are represented in C#. The original HTML also contains bespoke ocean shader noise/reflections, radar drawing, pyreflies, cloud sprites, ship mesh detailing, enemy cannon projectile arcs, and additional bribe/surrender interactions. Those need Unity-specific rendering/UI implementations and are not exact one-to-one conversions in this starter.
- `MarineAI` currently provides basic patrol/chase behavior. For a production spherical-world game, make marine movement use the same tangent-surface navigation as `ShipController` rather than ordinary straight-line world movement.
- Set the project to use the **Input Manager (Old)** or **Both** under Player Settings because these scripts use `Input.GetKey`.
- Create materials and prefabs in the Editor; references are intentionally exposed in the Inspector rather than hard-coded.
- TextMeshPro requires importing TMP Essentials when Unity prompts you.

## Suggested next pass
Build the detailed ship prefab, add a dedicated spherical-surface marine navigator, implement the radar with a UI `RawImage`, and port the original ocean GLSL into a Shader Graph or custom URP shader.
