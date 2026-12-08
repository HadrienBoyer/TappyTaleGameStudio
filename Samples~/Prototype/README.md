# Tappy Tale Game Studio — Prototype Sample

A playable two-level Unity 6 URP prototype featuring a persistent player, asynchronous level streaming, pickups, a key-locked chest, enemies, a boss arena, and a 100% UI Toolkit HUD.

## Automatic Setup on Import / Reimport

When you click **Import** (or **Reimport**) on this sample in **Package Manager**, `TappyTale.GameStudio.Editor` automatically generates all URP prototype assets directly inside this imported sample folder:

- `Scenes/PrototypePlay.unity` — playable two-level URP scene
- `Data/PrototypeDatabase.asset` — `GameDatabase` with `01 · Paper Courtyard` and `02 · Dread Arena`
- `Data/Prototype_PlayerData.asset` — shared health, coin, and key ScriptableObject variables
- `Data/Audio/`, `Data/Feedback/`, `Data/Hotspots/`, `Data/Levels/` — ScriptableObject definitions
- `Prefabs/`, `Materials/`, `Textures/`, `Audio/`, `VFX/` — procedural URP assets and synthesized SFX

You can also regenerate or open the play scene at any time from the Unity menu:
- **Tools > Tappy Tale > Open Prototype Play Scene**
- **Tools > Tappy Tale > Generate Prototype Kit**

## Quickstart

1. Open `Scenes/PrototypePlay.unity` in this folder and press **Play**.
2. Collect the **Courtyard Key**, unlock the chest, defeat the guards, and step onto the violet portal to transition into the boss arena.

### Controls

| Action | Keyboard / Mouse | Gamepad |
| --- | --- | --- |
| Move | `W` `A` `S` `D` | Left Stick |
| Dash | `Space` | East Button |
| Attack | Left Click / `J` | West Button |
| Interact | `E` | South Button |
