using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace TappyTale.EditorStudio
{
    internal static class StudioBrand
    {
        internal static readonly Color Ink = new Color32(32, 37, 33, 255);
        internal static readonly Color Paper = new Color32(245, 243, 237, 255);
        internal static readonly Color Mandarin = new Color32(243, 107, 63, 255);
        internal static readonly Color Workshop = new Color32(32, 43, 38, 255);
        internal static readonly Color Moss = new Color32(77, 100, 84, 255);
        internal static readonly Color Rule = new Color32(220, 222, 212, 255);
        internal static readonly Color Brick = new Color32(164, 58, 29, 255);

        internal static PackageInfo Package => PackageInfo.FindForAssembly(typeof(StudioBrand).Assembly);
        internal static string AssetRoot => (Package?.assetPath ?? "Packages/com.tappytale.gamestudio") + "/Editor/Studio/";

        private static Font headingFont;
        private static Font bodyFont;
        private static Font monoFont;
        private static Texture2D mark;
        private static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        internal static Font Heading => headingFont ??= Load<Font>("Brand/BricolageGrotesque-Bold.ttf");
        internal static Font Body => bodyFont ??= Load<Font>("Brand/InstrumentSans-Regular.ttf");
        internal static Font Mono => monoFont ??= Load<Font>("Brand/IBMPlexMono-Regular.ttf");
        internal static Texture2D Mark => mark ??= Load<Texture2D>("Brand/Avatar-64.png");

        internal static Texture Icon(string name)
        {
            var icon = LoadTexture("Icons/" + name + ".png");
            return icon != null ? icon : EditorGUIUtility.ObjectContent(null, typeof(ScriptableObject)).image;
        }

        internal static Texture2D LoadGizmo(string name) => LoadTexture("Gizmos/" + name + ".png");

        private static Texture2D LoadTexture(string path)
        {
            if (!icons.TryGetValue(path, out var icon) || icon == null)
            {
                icon = Load<Texture2D>(path);
                if (icon != null) icons[path] = icon;
            }
            return icon;
        }

        internal static T Load<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(AssetRoot + path);

        internal static void Apply(VisualElement root)
        {
            root.AddToClassList("ttgs-window");
            var sheet = Load<StyleSheet>("StudioBrand.uss");
            if (sheet != null && !root.styleSheets.Contains(sheet)) root.styleSheets.Add(sheet);
            if (Body != null) root.style.unityFontDefinition = FontDefinition.FromFont(Body);
        }

        internal static VisualElement Header(string title, string kicker)
        {
            var header = new VisualElement();
            header.AddToClassList("ttgs-header");
            if (Mark != null)
            {
                var icon = new Image { image = Mark, scaleMode = ScaleMode.ScaleToFit };
                icon.AddToClassList("ttgs-mark");
                header.Add(icon);
            }
            var text = new VisualElement();
            text.AddToClassList("ttgs-header-copy");
            text.Add(Label(kicker, "ttgs-kicker", Mono));
            text.Add(Label(title, "ttgs-title", Heading));
            header.Add(text);
            return header;
        }

        internal static Label Label(string text, string className, Font font = null)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            if (font != null) label.style.unityFontDefinition = FontDefinition.FromFont(font);
            return label;
        }

        internal static Button Button(string text, Action action, bool primary = false, string tooltip = null, Texture icon = null)
        {
            var button = new Button(action);
            button.AddToClassList("ttgs-button");
            if (primary) button.AddToClassList("ttgs-primary");
            if (!string.IsNullOrEmpty(tooltip)) button.tooltip = tooltip;

            if (icon != null)
            {
                var img = new Image { image = icon, scaleMode = ScaleMode.ScaleToFit };
                img.AddToClassList("ttgs-btn-icon");
                button.Add(img);
                var label = new Label(text);
                button.Add(label);
            }
            else
            {
                button.text = text;
            }
            return button;
        }
    }
}
