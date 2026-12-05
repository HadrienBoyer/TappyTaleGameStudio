using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace TappyTale.EditorStudio
{
    public sealed class StartWindow : EditorWindow
    {
        internal const string MenuPath = "Tools/Tappy Tale/Start Window";
        private const string GameMenu = "Tools/Tappy Tale/Game Editor";
        private static string ManualPreference => "TappyTale.GameStudio.ManualUrl:" + Application.dataPath;
        private VisualElement checks;
        private Button gameEditor;
        private Button onlineManual;
        private Label manualHint;

        [MenuItem(MenuPath, false, 0)]
        public static void Open()
        {
            var window = GetWindow<StartWindow>();
            window.titleContent = new GUIContent("TTGS Start", StudioBrand.Mark);
            window.minSize = new Vector2(390, 380);
            window.Show();
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            StudioBrand.Apply(root);
            root.Add(StudioBrand.Header("Start Window", "TAPPY TALE GAME STUDIO  /  01 SETUP"));

            var scroll = new ScrollView();
            scroll.AddToClassList("ttgs-start");
            root.Add(scroll);

            var actions = Row();
            gameEditor = StudioBrand.Button("Open Game Editor", () => EditorApplication.ExecuteMenuItem(GameMenu), true);
            actions.Add(gameEditor);
            actions.Add(StudioBrand.Button("Open Streamer", () => EditorApplication.ExecuteMenuItem("Tools/Tappy Tale/Streamer/Open Graph")));
            scroll.Add(actions);

            scroll.Add(StudioBrand.Label("Project checklist", "ttgs-section", StudioBrand.Heading));
            scroll.Add(StudioBrand.Label("Checks loaded APIs and project settings. 100% UI Toolkit — no Odin Inspector or uGUI required.", "ttgs-detail"));
            checks = new VisualElement();
            scroll.Add(checks);

            var utilities = Row();
            utilities.Add(StudioBrand.Button("Recheck", RefreshChecks));
            utilities.Add(StudioBrand.Button("Package Manager", () => EditorApplication.ExecuteMenuItem("Window/Package Management/Package Manager")));
            scroll.Add(utilities);

            scroll.Add(StudioBrand.Label("Documentation", "ttgs-section", StudioBrand.Heading));
            var manuals = Row();
            manuals.Add(StudioBrand.Button("Offline manual", OpenOfflineManual));
            onlineManual = StudioBrand.Button("Online manual", () =>
            {
                if (TryManualUrl(OnlineManualUrl(), out var uri)) Application.OpenURL(uri.AbsoluteUri);
            });
            manuals.Add(onlineManual);
            scroll.Add(manuals);
            manualHint = StudioBrand.Label("", "ttgs-detail");
            scroll.Add(manualHint);

            var configure = new Foldout { text = "Configure online manual URL" };
            var address = new TextField("HTTPS URL") { value = EditorPrefs.GetString(ManualPreference, ""), isDelayed = true };
            address.RegisterValueChangedCallback(change =>
            {
                var value = change.newValue.Trim();
                if (value.Length != 0 && !TryManualUrl(value, out _))
                {
                    address.SetValueWithoutNotify(EditorPrefs.GetString(ManualPreference, ""));
                    manualHint.text = "Enter a valid HTTPS URL. The previous setting was preserved.";
                    return;
                }
                if (value.Length == 0) EditorPrefs.DeleteKey(ManualPreference);
                else EditorPrefs.SetString(ManualPreference, value);
                UpdateManualLink();
            });
            configure.Add(address);
            scroll.Add(configure);

            UpdateManualLink();
            RefreshChecks();
        }

        private void OnFocus()
        {
            if (checks != null) RefreshChecks();
        }

        private void RefreshChecks()
        {
            checks.Clear();
            var packages = PackageInfo.GetAllRegisteredPackages();
            string Version(string id) => packages.FirstOrDefault(package => package.name == id)?.version;

            bool gameEditorLoaded = FindType("TappyTale.GameEditor.GameEditorWindow, TappyTale.GameStudio.Editor") != null;
            gameEditor.SetEnabled(gameEditorLoaded);
            AddCheck("Game Editor (UI Toolkit)", gameEditorLoaded ? "Ready" : "Not available",
                gameEditorLoaded
                    ? "Native Unity 6 UI Toolkit Game Editor, Level Grid, Scene Overlay and Streamer Graph are ready."
                    : "GameEditorWindow failed to load. Check the Console for compilation errors.");

            bool uitkRuntime = typeof(UIDocument) != null && typeof(PanelSettings) != null;
            AddCheck("UI Toolkit Runtime", uitkRuntime ? "Ready" : "Not available",
                uitkRuntime
                    ? "UIDocument and PanelSettings are available for the HUD, feedback presenter, and SceneFlow."
                    : "Enable com.unity.modules.uielements in Package Manager.");

            var inputVersion = Version("com.unity.inputsystem");
            bool inputLoaded = inputVersion != null && FindType("UnityEngine.InputSystem.InputSystem, Unity.InputSystem") != null;
#if ENABLE_INPUT_SYSTEM
            const bool inputEnabled = true;
#else
            const bool inputEnabled = false;
#endif
            AddCheck("Input System", !inputLoaded ? "Not available" : inputEnabled ? "Ready" : "Setup needed",
                !inputLoaded ? "Resolve com.unity.inputsystem in Package Manager."
                : inputEnabled ? $"Version {inputVersion}; the new input backend is enabled."
                : "In Project Settings > Player, set Active Input Handling to Input System Package (New) or Both.");

            CheckPipeline(Version("com.unity.render-pipelines.universal"));
        }

        private void CheckPipeline(string version)
        {
            var urpType = FindType("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset, Unity.RenderPipelines.Universal.Runtime");
            if (version == null || urpType == null)
            {
                AddCheck("Universal Render Pipeline", "Not available", "Resolve com.unity.render-pipelines.universal in Package Manager.");
                return;
            }

            var active = GraphicsSettings.currentRenderPipeline;
            if (!urpType.IsInstanceOfType(active))
            {
                AddCheck("Universal Render Pipeline", "Setup needed", $"URP {version} is installed, but {active?.name ?? "Built-in"} is active. Check Project Settings > Graphics and the current Quality override.");
                return;
            }

            using var serialized = new SerializedObject(active);
            var renderers = serialized.FindProperty("m_RendererDataList");
            int index = serialized.FindProperty("m_DefaultRendererIndex")?.intValue ?? -1;
            bool hasRenderer = renderers != null && index >= 0 && index < renderers.arraySize
                && renderers.GetArrayElementAtIndex(index).objectReferenceValue != null;
            AddCheck("Universal Render Pipeline", hasRenderer ? "Ready" : "Setup needed", hasRenderer
                ? $"URP {version} is active ({active.name}) with a default renderer assigned."
                : $"{active.name} is active. Check its default renderer assignment.");
        }

        private void AddCheck(string name, string status, string detail)
        {
            var card = new VisualElement();
            card.AddToClassList("ttgs-card");
            var heading = Row();
            heading.Add(StudioBrand.Label(name, "ttgs-check-name", StudioBrand.Heading));
            var badge = StudioBrand.Label(status, "ttgs-badge", StudioBrand.Mono);
            if (status != "Ready") badge.AddToClassList("ttgs-attention");
            heading.Add(badge);
            card.Add(heading);
            card.Add(StudioBrand.Label(detail, "ttgs-detail"));
            checks.Add(card);
        }

        private static Type FindType(string name)
        {
            try { return Type.GetType(name, false); }
            catch (FileNotFoundException) { return null; }
            catch (FileLoadException) { return null; }
            catch (TypeLoadException) { return null; }
            catch (BadImageFormatException) { return null; }
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.AddToClassList("ttgs-row");
            return row;
        }

        private static void OpenOfflineManual()
        {
            var package = StudioBrand.Package;
            string path = package == null ? null : Path.Combine(package.resolvedPath, "README.md");
            if (path != null && File.Exists(path)) EditorUtility.OpenWithDefaultApp(path);
            else EditorUtility.DisplayDialog("Offline manual", "README.md was not found in the Game Studio package.", "OK");
        }

        private static string OnlineManualUrl() => EditorPrefs.GetString(ManualPreference, StudioBrand.Package?.documentationUrl ?? "");

        private static bool TryManualUrl(string value, out Uri uri) => Uri.TryCreate(value, UriKind.Absolute, out uri)
            && uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host) && string.IsNullOrEmpty(uri.UserInfo);

        private void UpdateManualLink()
        {
            bool available = TryManualUrl(OnlineManualUrl(), out _);
            onlineManual.SetEnabled(available);
            manualHint.text = available ? "Opens in your browser." : "No online manual URL is configured. The offline manual is available.";
        }
    }
}
