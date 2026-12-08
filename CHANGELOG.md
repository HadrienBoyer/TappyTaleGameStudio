# Changelog

## 1.0.3 — Importable Prototype Sample & Package Metadata

- **Fixed Prototype sample import/reimport**: Un-ignored `Samples~/` in `.gitignore`, added `Samples~/Prototype/README.md`, and wired `PrototypeSampleAutoBuilder` + parameterized `PrototypeAssetGenerator.GenerateAll(targetRoot)` so Unity Package Manager displays a non-zero sample size with enabled **Import** / **Reimport** buttons and automatically generates the playable URP prototype inside the imported sample folder.
- **Added package author metadata**: Set `author` (`Hadrien Boyer`) in `package.json` so Package Manager no longer displays `Author unknown`.

## 1.0.2 — Missing Meta File Fix

- **Added `LICENSE.md.meta`**: Fixed Unity immutable package warning (`Asset Packages/com.tappytale.gamestudio/LICENSE.md has no meta file, but it's in an immutable folder`).

## 1.0.1 — Cloud Dev Environment Setup

- **Repo-scoped cloud environment setup**: Added `.agents/environment.json` to automatically configure headless cloud sessions with CSharpier (`dotnet tool update -g csharpier`), PyYAML (`pyyaml`), and `$HOME/.dotnet/tools` on `PATH` for C# syntax checking and Unity `.meta`/YAML validation.

## 1.0.0 — 100% UI Toolkit Edition

- **Zero Odin Inspector dependency**: Rebuilt `GameEditorWindow` from scratch using Unity 6 UI Toolkit (`EditorWindow`, `TwoPaneSplitView`, `TreeView`, `InspectorElement`, `ObjectField`, `ToolbarSearchField`, `PopupField`).
- **Zero IMGUI windows/overlays**: Rebuilt `LevelGridView` as a native UI Toolkit `VisualElement` with `Painter2D` rendering, pointer capture painting, zoom, and drag-and-drop; rebuilt `LevelEditorSceneOverlay` as a native UI Toolkit `Overlay`; stripped all IMGUI helpers from `StudioBrand`.
- **Zero uGUI dependency**: Rebuilt `OverlayUI`, `SceneFlow`, `PrototypeHudController`, and `PrototypeFeedbackPresenter` with runtime `UIDocument`, self-contained `PanelSettings`, `RuntimePanelUtils.CameraTransformWorldToPanel`, and `Runtime/Resources/TappyTaleRuntimeUI.uss`.
- **Updated Start Window**: Checks Game Editor (UI Toolkit), UI Toolkit Runtime, Input System, and URP readiness.
- **100% asset & sample compatibility**: Preserved package ID (`com.tappytale.gamestudio`), namespaces, ScriptableObject types, serialized field names, and `.meta` GUIDs.
