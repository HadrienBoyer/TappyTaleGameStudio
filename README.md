# Tappy Tale Game Studio (UI Toolkit Edition)

**Tappy Tale Game Studio** is a **100% UI Toolkit** Unity 6 URP package for authoring grid-based levels, ScriptableObject game data, and in-scene level streaming — with **zero Odin Inspector, zero IMGUI windows, and zero uGUI dependencies**. It ships with a playable two-level URP prototype, a runtime UI Toolkit HUD & pause/save system, and a node graph editor for routing gameplay events.

## Key Features

- **100% Unity 6 UI Toolkit**: Editor windows (`TwoPaneSplitView`, `TreeView`, `InspectorElement`, `Painter2D` 2D grid, Scene View `Overlay`) and runtime UI (`UIDocument`, self-contained `PanelSettings`, `.uss`/`.tss` styling) with zero third-party UI or inspector dependencies.
- **ScriptableObject-Driven Architecture**: Decoupled game databases, shared variables (`IntVariable`, `StringSetVariable`), event channels (`AudioEventChannel`, `FeedbackEventChannel`, `LevelEventChannel`), and `RuntimeSet` tracking.
- **2D Grid & Scene View Level Authoring**: Paint and drag-and-drop hotspots onto a zoomable 2D grid or directly in the Scene View with live preview and editor blockout generation.
- **In-Scene Level Streaming & Node Graph**: Route level loads, events, and scene transitions visually with the Streamer Graph window and `StreamerRuntime`.
- **Runtime HUD, Scene Flow & Pause Menu**: Automatic UI Toolkit HUD, loading screens with progress bars and hints (`SceneFlow`), plus a built-in pause menu with settings and save service.
- **Playable Prototype Sample**: Two-level URP sample featuring a persistent player, dash/attack/interact controls, pickups, a key-locked chest, and portal transition.

## Requirements

- **Unity**: `6000.6.7f1` (Unity 6) with **Universal Render Pipeline (URP)** `17.6.0`
- **Packages** (resolved automatically via UPM):
  - `com.unity.inputsystem` (`1.20.1`)
  - `com.unity.render-pipelines.universal` (`17.6.0`)
  - `com.unity.modules.uielements`, `audio`, `animation`, `jsonserialize`, `particlesystem`, `physics`

## Installation

### Option 1: Install via Git URL (Recommended)

1. Open a Unity **6000.6.7f1** URP project.
2. Open **Window > Package Management > Package Manager**.
3. Click **+ > Install package from git URL...** and enter:
   ```text
   https://github.com/HadrienBoyer/TappyTaleGameStudio.git
   ```

### Option 2: Install from Disk

1. Clone or download this repository.
2. In **Window > Package Management > Package Manager**, choose **+ > Install package from disk...** and select `package.json`.

### Post-Install Setup

- In **Project Settings > Player**, set **Active Input Handling** to **Input System Package (New)** or **Both**.
- Open **Tools > Tappy Tale > Start Window** to verify the UI Toolkit Game Editor, UI Toolkit Runtime, Input System, and active URP asset.

## Quickstart (Prototype Sample)

1. In **Package Manager**, select **Tappy Tale Game Studio > Samples > Prototype > Import**.
2. Open the imported sample's `Scenes/PrototypePlay.unity` and enter **Play Mode**.

### Controls

| Action | Keyboard / Mouse | Gamepad |
| --- | --- | --- |
| Move | `W` `A` `S` `D` | Left Stick |
| Dash | `Space` | East Button |
| Attack | Left Click / `J` | West Button |
| Interact | `E` | South Button |

Collect the **Courtyard Key**, open the chest, and step on the portal — your player, health, coins, and keys carry over seamlessly to the arena.

## Player Data & UI Toolkit HUD

Open the imported sample's `Data/Prototype_PlayerData.asset` to inspect its health, coin, and key variables. In `Scenes/PrototypePlay.unity`, collecting a coin updates the **COINS** counter immediately. Starting HP comes from the placed Player Definition's **Max Health**, and damage, healing, and pickups update the shared ScriptableObject variables throughout the run.

To wire your own scene:
1. Create a Player Data asset via **Assets > Create > Tappy Tale > Game Editor > Player Data**.
2. Assign an **Int Variable** for health, an **Int Variable** for coins, and a **String Set Variable** for keys.
3. Assign the Player Data asset to the scene's **GameManager**, then assign that manager to a **PrototypeHudController**.

The HUD creates its runtime `UIDocument` and `PanelSettings` automatically and styles itself with `Runtime/Resources/TappyTaleRuntimeUI.uss`.

## Authoring Game Data & Levels

Open **Tools > Tappy Tale > Game Editor** and select an existing database (such as the sample's `PrototypeDatabase`) or click **New DB**. New assets are written under `Assets/TappyTaleGameStudio`.

| Section | What You Can Edit |
| --- | --- |
| **Levels** | Dimensions, origin, cell size, placements, and player arrival markers |
| **Characters** | Player health, speed, and damage; enemy and boss health, movement, contact-damage parameters, coin rewards, and boss phase notes |
| **Items** | Catalog of health, currency, key, and custom items; pickups defining world prefab and quantity; catalog references for pickups and locks |
| **World** | Interactables, locks, triggers, dialogue, delays, events, and level exits |
| **Feedback** | Project audio cues, feedback cues, palettes, and map marker profiles |

- Use **+ Level**, **+ Hotspot**, and **+ Item** to add new definitions.
- Drag a hotspot from the palette onto the 2D level grid or directly into the Scene View when **Scene Preview** is active.
- Use **Ctrl/Cmd + Scroll** or the zoom controls to scale the 2D grid.
- Click **Generate/Update Blockout** to save an editor-only visual snapshot.

## Level Streaming & Node Graph

1. Assign a `GameDatabase` to a `GameManager` and enable **Stream Levels**.
2. Open **Tools > Tappy Tale > Streamer > New Graph** to author a routing graph.
3. Assign the graph and the scene's `GameManager` to a `StreamerRuntime`, then trigger routes via `TriggerEvent("eventName")`.

## Scene Flow, Transitions & Pause Menu

- **Scene Flow**: **Scene** and **Start** routes on a `StreamerRuntime` use `SceneFlow.TryLoad(scenePath, settings, hint)`, rendering the loading screen, progress bar, hints, and fade-out via a runtime UI Toolkit `UIDocument`.
- **Pause Menu & Save Service**: `Runtime/UI/PauseMenu/` provides `PauseMenuController`, `GameSettings`, and `GameSaveService` for runtime pause UI, settings management, and save persistence.

## Package Layout

```text
package.json
README.md
CHANGELOG.md
Runtime/
  TappyTale.Runtime.asmdef
  GameManager.cs
  GameManager.Streaming.cs
  LevelRuntime.cs
  OverlayUI.cs
  SceneFlow.cs
  Resources/
    TappyTaleRuntimeTheme.tss
    TappyTaleRuntimeUI.uss
  Data/
    TappyTale.Data.asmdef
    ...
  Prototype/
  Streamer/
  UI/PauseMenu/
Editor/
  TappyTale.GameStudio.Editor.asmdef
  GameEditor/GameEditorWindow.cs
  LevelEditor/LevelGridView.cs
  LevelEditor/LevelSceneView.cs
  Streamer/StreamerGraphWindow.cs
  Studio/StartWindow.cs
  Studio/StudioBrand.cs
  Studio/StudioBrand.uss
Shared/
  Shaders/
Samples~/Prototype/
```

## Changelog

See [CHANGELOG.md](CHANGELOG.md) for release notes.

## License

This project is licensed under the MIT License — see [LICENSE.md](LICENSE.md) for details.
