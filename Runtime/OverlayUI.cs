using UnityEngine;
using UnityEngine.UIElements;

namespace TappyTale.Runtime
{
    /// <summary>
    /// Creates runtime UI Toolkit UIDocuments with self-contained PanelSettings, ThemeStyleSheet and shared USS.
    /// </summary>
    internal static class OverlayUI
    {
        private static ThemeStyleSheet cachedTheme;
        private static StyleSheet cachedStyleSheet;

        public sealed class OverlayHandle
        {
            public GameObject GameObject;
            public UIDocument Document;
            public PanelSettings PanelSettings;
            public ThemeStyleSheet FallbackTheme;
            public VisualElement Root => Document != null ? Document.rootVisualElement : null;

            public void Dispose()
            {
                if (GameObject != null) Object.Destroy(GameObject);
                if (PanelSettings != null) Object.Destroy(PanelSettings);
                if (FallbackTheme != null) Object.Destroy(FallbackTheme);
                GameObject = null;
                Document = null;
                PanelSettings = null;
                FallbackTheme = null;
            }
        }

        public static OverlayHandle CreateDocument(Transform parent, string name, int sortingOrder, bool blockInput = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.name = name + "_PanelSettings";
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1280, 720);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 0.5f;
            panelSettings.sortingOrder = sortingOrder;

            if (cachedTheme == null)
                cachedTheme = Resources.Load<ThemeStyleSheet>("TappyTaleRuntimeTheme");

            ThemeStyleSheet fallbackTheme = null;
            if (cachedTheme != null)
            {
                panelSettings.themeStyleSheet = cachedTheme;
            }
            else
            {
                fallbackTheme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
                fallbackTheme.name = name + "_Theme";
                panelSettings.themeStyleSheet = fallbackTheme;
            }

            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.sortingOrder = sortingOrder;

            var root = doc.rootVisualElement;
            root.AddToClassList("tt-overlay-root");
            root.pickingMode = blockInput ? PickingMode.Position : PickingMode.Ignore;

            if (cachedStyleSheet == null)
                cachedStyleSheet = Resources.Load<StyleSheet>("TappyTaleRuntimeUI");
            if (cachedStyleSheet != null && !root.styleSheets.Contains(cachedStyleSheet))
                root.styleSheets.Add(cachedStyleSheet);

            return new OverlayHandle
            {
                GameObject = go,
                Document = doc,
                PanelSettings = panelSettings,
                FallbackTheme = fallbackTheme
            };
        }
    }
}
