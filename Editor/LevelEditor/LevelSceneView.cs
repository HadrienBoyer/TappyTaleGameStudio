#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using TappyTale.EditorStudio;
using TappyTale.GameEditor.Data;
using TappyTale.Runtime;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace TappyTale.LevelEditor
{
    public sealed class LevelSceneView : IDisposable
    {
        public static LevelSceneView Current { get; private set; }
        public static event Action ActiveStateChanged;

        public LevelEditingSession Session => session;

        private readonly LevelEditingSession session;
        private LevelBlockoutBuilder builder;
        private GameObject preview;
        private GameObject hiddenSnapshot;
        private bool dirty = true;
        private string layoutKey;
        private readonly Dictionary<string, GameObject> representations = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, string> representationKeys = new Dictionary<string, string>();
        private bool enabled;
        public bool Titles = true, Descriptions = true, Icons = true;
        public bool Guides = true;

        public bool Enabled
        {
            get => enabled;
            set
            {
                if (enabled == value) return;
                enabled = value;
                Invalidate();
                if (!value) Clear();
                SceneView.RepaintAll();
                ActiveStateChanged?.Invoke();
            }
        }

        public LevelSceneView(LevelEditingSession session)
        {
            this.session = session;
            Current = this;
            SceneView.duringSceneGui += Draw;
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            EditorApplication.playModeStateChanged += PlayMode;
            ActiveStateChanged?.Invoke();
        }

        public void Invalidate()
        {
            dirty = true;
            SceneView.RepaintAll();
            ActiveStateChanged?.Invoke();
        }

        private void PlayMode(PlayModeStateChange state) { Clear(); dirty = true; }

        public void Clear()
        {
            if (hiddenSnapshot != null) SceneVisibilityManager.instance.Show(hiddenSnapshot, true);
            hiddenSnapshot = null;
            if (preview != null) UnityEngine.Object.DestroyImmediate(preview);
            preview = null;
            builder?.Dispose();
            builder = null;
            layoutKey = null;
            representations.Clear();
            representationKeys.Clear();
        }

        public void Dispose()
        {
            if (Current == this) Current = null;
            session.EndStroke();
            Clear();
            SceneView.duringSceneGui -= Draw;
            AssemblyReloadEvents.beforeAssemblyReload -= Clear;
            EditorApplication.playModeStateChanged -= PlayMode;
            ActiveStateChanged?.Invoke();
        }

        public void Frame()
        {
            if (session.Level == null) return;
            var level = session.Level;
            var view = SceneView.lastActiveSceneView;
            if (view == null) view = EditorWindow.GetWindow<SceneView>();
            view.Frame(new Bounds(
                level.origin + new Vector3((level.columns - 1) * level.cellSize * 0.5f, 1f, (level.rows - 1) * level.cellSize * 0.5f),
                new Vector3(level.columns * level.cellSize, 3f, level.rows * level.cellSize)), false);
        }

        private void Rebuild()
        {
            var level = session.Level;
            string nextLayout = level.GetEntityId().GetHashCode() + ":" + level.columns + ":" + level.rows + ":" + level.cellSize + ":" + level.origin;
            if (preview == null || layoutKey != nextLayout)
            {
                Clear();
                layoutKey = nextLayout;
                builder = new LevelBlockoutBuilder();
                preview = new GameObject("Tappy Tale · Temporary Scene Preview") { hideFlags = HideFlags.HideAndDontSave };
                builder.Floor(preview.transform, level, false);
            }
            dirty = false;
            var alive = new HashSet<string>();
            foreach (var p in level.placements)
            {
                if (p == null || !session.Contains(p.x, p.y)) continue;
                var d = session.Definition(p);
                alive.Add(p.id);
                string key = JsonUtility.ToJson(p) + (d != null ? EditorJsonUtility.ToJson(d) : "missing");
                if (representationKeys.TryGetValue(p.id, out var previous) && previous == key) continue;
                if (representations.TryGetValue(p.id, out var old) && old != null) UnityEngine.Object.DestroyImmediate(old);
                representations[p.id] = builder.Representation(preview.transform, level, p, d, false);
                representationKeys[p.id] = key;
            }
            var removed = new List<string>();
            foreach (var pair in representations)
                if (!alive.Contains(pair.Key))
                {
                    if (pair.Value != null) UnityEngine.Object.DestroyImmediate(pair.Value);
                    removed.Add(pair.Key);
                }
            foreach (var id in removed)
            {
                representations.Remove(id);
                representationKeys.Remove(id);
            }
        }

        private void Draw(SceneView view)
        {
            if (!enabled || session.Level == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null) { Clear(); return; }
            if (dirty && Event.current.type == EventType.Layout) Rebuild();
            if (preview != null && preview.scene != SceneManager.GetActiveScene())
                SceneManager.MoveGameObjectToScene(preview, SceneManager.GetActiveScene());
            var binding = LevelBlockoutBuilder.Find(session.Database, session.Level);
            if (binding != null && binding.generatedContent != null && !SceneVisibilityManager.instance.IsHidden(binding.generatedContent))
            {
                hiddenSnapshot = binding.generatedContent;
                SceneVisibilityManager.instance.Hide(hiddenSnapshot, true);
            }
            LevelGizmos.Draw(session, Titles, Descriptions, Icons, Guides, view);

            Event evt = Event.current;
            int control = GUIUtility.GetControlID("TappyTaleSceneGrid".GetHashCode(), FocusType.Passive);

            if (evt.type == EventType.KeyDown)
            {
                if (evt.keyCode == KeyCode.Escape)
                {
                    session.Escape();
                    if (GUIUtility.hotControl == control) GUIUtility.hotControl = 0;
                    ActiveStateChanged?.Invoke();
                    view.Repaint();
                    evt.Use();
                }
                else if (evt.keyCode == KeyCode.Alpha1)
                {
                    session.EndStroke(); session.Tool = LevelEditTool.Select; ActiveStateChanged?.Invoke(); view.Repaint(); evt.Use();
                }
                else if (evt.keyCode == KeyCode.Alpha2)
                {
                    session.EndStroke(); session.Tool = LevelEditTool.Paint; ActiveStateChanged?.Invoke(); view.Repaint(); evt.Use();
                }
                else if (evt.keyCode == KeyCode.Alpha3)
                {
                    session.EndStroke(); session.Tool = LevelEditTool.Erase; ActiveStateChanged?.Invoke(); view.Repaint(); evt.Use();
                }
            }

            if (evt.rawType == EventType.MouseUp && GUIUtility.hotControl == control)
            {
                session.EndStroke();
                GUIUtility.hotControl = 0;
                evt.Use();
            }
            if (evt.alt || evt.button == 2 || Tools.current == Tool.View) return;

            var ray = HandleUtility.GUIPointToWorldRay(evt.mousePosition);
            var plane = new Plane(Vector3.up, session.Level.origin);
            if (evt.type == EventType.MouseMove || evt.type == EventType.MouseLeaveWindow) view.Repaint();
            if (!plane.Raycast(ray, out float distance)) return;
            var cell = LevelEditingSession.WorldToCell(session.Level, ray.GetPoint(distance));
            if (!session.Contains(cell.x, cell.y)) return;
            if (evt.type == EventType.Layout) HandleUtility.AddDefaultControl(control);
            if (evt.type == EventType.Repaint && view.drawGizmos)
            {
                var drag = LevelGridView.DroppedDefinition();
                bool blocked = drag != null
                    ? session.Database.FindHotspot(drag.Id) != drag
                    : session.Tool == LevelEditTool.Paint && session.Brush == null;
                var tool = drag != null ? LevelEditTool.Paint : session.Tool;
                LevelGizmos.DrawHover(session.Level, cell, tool, blocked);
            }
            if (evt.type == EventType.MouseDown && evt.button == 0 && HandleUtility.nearestControl == control)
            {
                GUIUtility.hotControl = control;
                session.Apply(cell.x, cell.y);
                ActiveStateChanged?.Invoke();
                evt.Use();
            }
            else if (evt.type == EventType.MouseDrag && evt.button == 0 && GUIUtility.hotControl == control)
            {
                session.Apply(cell.x, cell.y);
                evt.Use();
            }
            else if (evt.type == EventType.ContextClick)
            {
                var menu = new GenericMenu();
                int x = cell.x, y = cell.y;
                var placement = session.At(x, y);
                if (placement != null)
                {
                    menu.AddItem(new GUIContent("Select Hotspot"), false, () => session.Select(placement));
                    menu.AddItem(new GUIContent("Delete Hotspot"), false, () => session.Remove(x, y));
                }
                else menu.AddDisabledItem(new GUIContent("Empty cell"));
                menu.ShowAsContext();
                evt.Use();
            }
            var dropped = LevelGridView.DroppedDefinition();
            if (dropped != null && (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform))
            {
                bool valid = session.Database.FindHotspot(dropped.Id) == dropped;
                DragAndDrop.visualMode = valid ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                if (valid && evt.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    session.Place(dropped, cell.x, cell.y);
                    DragAndDrop.SetGenericData(LevelGridView.DragKey, null);
                    ActiveStateChanged?.Invoke();
                }
                evt.Use();
            }
        }

        public static void DrawCells(LevelEditingSession data, bool titles, bool descriptions, bool icons, SceneView view) =>
            LevelGizmos.Draw(data, titles, descriptions, icons, true, view);
    }

    [InitializeOnLoad]
    internal static class LevelBlockoutLifecycle
    {
        private static readonly Dictionary<LevelBlockout, LevelEditingSession> snapshots = new Dictionary<LevelBlockout, LevelEditingSession>();
        static LevelBlockoutLifecycle()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode)
                    foreach (var b in Resources.FindObjectsOfTypeAll<LevelBlockout>())
                        if (b != null && b.gameObject.scene.IsValid() && b.gameObject.activeSelf)
                        { b.restoreAfterPlay = true; b.gameObject.SetActive(false); }
                if (state == PlayModeStateChange.EnteredEditMode)
                    foreach (var b in Resources.FindObjectsOfTypeAll<LevelBlockout>())
                        if (b != null && b.restoreAfterPlay) { b.restoreAfterPlay = false; b.gameObject.SetActive(true); }
            };
            SceneView.duringSceneGui += view =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || !view.drawGizmos || Event.current.type != EventType.Repaint
                    || UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null) return;
                foreach (var b in Resources.FindObjectsOfTypeAll<LevelBlockout>())
                {
                    if (b == null || !b.gameObject.activeInHierarchy || b.gameObject.scene != SceneManager.GetActiveScene() || b.level == null || b.database == null) continue;
                    if (b.generatedContent != null && SceneVisibilityManager.instance.IsHidden(b.generatedContent)) continue;
                    if (!snapshots.TryGetValue(b, out var data)) { data = new LevelEditingSession(); snapshots[b] = data; }
                    data.Bind(b.database, b.level);
                    LevelSceneView.DrawCells(data, true, true, true, view);
                }
            };
            Undo.undoRedoPerformed += ClearCache;
            EditorApplication.projectChanged += ClearCache;
            Undo.postprocessModifications += modifications => { ClearCache(); return modifications; };
            EditorSceneManagerHook();
        }
        private static void EditorSceneManagerHook()
        {
            UnityEditor.SceneManagement.EditorSceneManager.sceneClosed += _ => ClearCache();
        }
        private static void ClearCache() { snapshots.Clear(); }
    }

    [Overlay(typeof(SceneView), "tappytale-level-editor-overlay", "Level Editor", true)]
    public sealed class LevelEditorSceneOverlay : Overlay
    {
        private static readonly string[] Categories = { "All", "Player", "Enemy", "Boss", "Interactable", "Pickable", "Trigger" };

        private VisualElement root;
        private int selectedCategoryFilter;
        private HotspotDefinition pendingDrag;
        private Vector2 pendingDragStart;

        public override VisualElement CreatePanelContent()
        {
            root = new VisualElement();
            StudioBrand.Apply(root);
            root.AddToClassList("ttgs-overlay-root");

            root.RegisterCallback<AttachToPanelEvent>(_ => LevelSceneView.ActiveStateChanged += Rebuild);
            root.RegisterCallback<DetachFromPanelEvent>(_ => LevelSceneView.ActiveStateChanged -= Rebuild);

            Rebuild();
            return root;
        }

        private void Rebuild()
        {
            if (root == null) return;
            root.Clear();

            var active = LevelSceneView.Current;
            if (active == null || !active.Enabled || active.Session == null || active.Session.Level == null || active.Session.Database == null)
            {
                root.Add(StudioBrand.Label("Activate Scene Preview in Game Editor to enable Level Editing in Scene.", "ttgs-overlay-info"));
                return;
            }

            var session = active.Session;

            // 1. Tool buttons
            var toolRow = new VisualElement();
            toolRow.AddToClassList("ttgs-overlay-row");
            AddToolButton(toolRow, session, LevelEditTool.Select, "Select", "Select", "Select a placement (1 or Esc)");
            AddToolButton(toolRow, session, LevelEditTool.Paint, "Paint", "Paint", "Paint with the active hotspot (2)");
            AddToolButton(toolRow, session, LevelEditTool.Erase, "Erase", "Erase", "Erase placements (3)");
            root.Add(toolRow);

            // 2. Category filter row
            var catRow = new VisualElement();
            catRow.AddToClassList("ttgs-overlay-row");
            for (int i = 0; i < Categories.Length; i++)
            {
                int index = i;
                var btn = StudioBrand.Button(Categories[i], () =>
                {
                    selectedCategoryFilter = index;
                    Rebuild();
                });
                btn.AddToClassList("ttgs-button-compact");
                if (selectedCategoryFilter == index) btn.AddToClassList("ttgs-active");
                catRow.Add(btn);
            }
            root.Add(catRow);

            // 3. Hotspots palette
            var hotspots = session.Database.AllHotspots()
                .Where(d => d != null && (selectedCategoryFilter == 0 || (int)d.Kind == selectedCategoryFilter - 1))
                .ToList();

            if (hotspots.Count == 0)
            {
                root.Add(StudioBrand.Label("No hotspots match category.", "ttgs-overlay-info"));
            }
            else
            {
                var scroll = new ScrollView(ScrollViewMode.Horizontal);
                scroll.AddToClassList("ttgs-overlay-scroll");
                foreach (var def in hotspots)
                {
                    var captured = def;
                    bool isActiveBrush = session.Brush == captured && session.Tool == LevelEditTool.Paint;

                    var tile = new VisualElement();
                    tile.AddToClassList("ttgs-overlay-tile");
                    if (isActiveBrush) tile.AddToClassList("ttgs-overlay-tile-active");
                    tile.tooltip = $"{captured.displayName} ({captured.Kind})\n{captured.description}\nClick to paint · Drag to place";

                    var stripe = new VisualElement();
                    stripe.AddToClassList("ttgs-overlay-tile-stripe");
                    Color kindColor = captured.editorColor;
                    kindColor.a = 1f;
                    stripe.style.backgroundColor = kindColor;
                    tile.Add(stripe);

                    var iconTex = HotspotEditorStyle.Icon(captured);
                    if (iconTex != null)
                    {
                        var img = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        img.AddToClassList("ttgs-overlay-tile-icon");
                        tile.Add(img);
                    }

                    var copy = new VisualElement();
                    copy.AddToClassList("ttgs-overlay-tile-copy");
                    copy.pickingMode = PickingMode.Ignore;
                    var title = StudioBrand.Label(ShortString(captured.displayName, 12), "ttgs-overlay-tile-title");
                    title.pickingMode = PickingMode.Ignore;
                    var kind = StudioBrand.Label(captured.Kind.ToString(), "ttgs-overlay-tile-kind", StudioBrand.Mono);
                    kind.pickingMode = PickingMode.Ignore;
                    copy.Add(title);
                    copy.Add(kind);
                    tile.Add(copy);

                    tile.RegisterCallback<PointerDownEvent>(evt =>
                    {
                        if (evt.button != 0) return;
                        pendingDrag = captured;
                        pendingDragStart = evt.position;
                    });
                    tile.RegisterCallback<PointerMoveEvent>(evt =>
                    {
                        if (pendingDrag == captured && ((Vector2)evt.position - pendingDragStart).sqrMagnitude > 16f)
                        {
                            DragAndDrop.PrepareStartDrag();
                            DragAndDrop.objectReferences = new UnityEngine.Object[] { captured };
                            DragAndDrop.SetGenericData(LevelGridView.DragKey, captured);
                            DragAndDrop.StartDrag(captured.displayName);
                            pendingDrag = null;
                        }
                    });
                    tile.RegisterCallback<PointerUpEvent>(evt =>
                    {
                        if (evt.button == 0 && pendingDrag == captured)
                        {
                            session.Brush = captured;
                            session.Tool = LevelEditTool.Paint;
                            session.Select(null);
                            pendingDrag = null;
                            SceneView.RepaintAll();
                            Rebuild();
                        }
                    });

                    scroll.Add(tile);
                }
                root.Add(scroll);
            }

            // 4. Status bar
            var status = new VisualElement();
            status.AddToClassList("ttgs-overlay-status");

            if (session.Tool == LevelEditTool.Paint && session.Brush != null)
            {
                var swatch = new VisualElement();
                swatch.AddToClassList("ttgs-overlay-swatch");
                Color c = session.Brush.editorColor;
                c.a = 1f;
                swatch.style.backgroundColor = c;
                status.Add(swatch);
                status.Add(StudioBrand.Label($"Brush: {session.Brush.displayName}", "ttgs-overlay-status-text", StudioBrand.Mono));
            }
            else if (session.Tool == LevelEditTool.Paint)
            {
                status.Add(StudioBrand.Label("Click a hotspot above to equip brush", "ttgs-overlay-status-text", StudioBrand.Mono));
            }
            else if (session.Tool == LevelEditTool.Select)
            {
                string selText = session.Selected != null
                    ? $"Selected: {HotspotEditorStyle.Title(session.Definition(session.Selected), session.Selected)} [{session.Selected.x},{session.Selected.y}]"
                    : "Select: Click hotspot on grid";
                status.Add(StudioBrand.Label(selText, "ttgs-overlay-status-text", StudioBrand.Mono));
            }
            else
            {
                status.Add(StudioBrand.Label("Erase: Click grid cell to delete", "ttgs-overlay-status-text", StudioBrand.Mono));
            }

            var frameBtn = StudioBrand.Button("Frame", active.Frame, false, "Frame the level grid", LevelGizmos.Icon("Frame-16"));
            frameBtn.AddToClassList("ttgs-button-compact");
            status.Add(frameBtn);

            AddAnnotationToggle(status, "T", "Show titles", active.Titles, v => { active.Titles = v; SceneView.RepaintAll(); Rebuild(); });
            AddAnnotationToggle(status, "I", "Show placement symbols", active.Icons, v => { active.Icons = v; SceneView.RepaintAll(); Rebuild(); });
            AddAnnotationToggle(status, "D", "Show descriptions", active.Descriptions, v => { active.Descriptions = v; SceneView.RepaintAll(); Rebuild(); });
            AddAnnotationToggle(status, "G", "Show grid bounds, origin and facing", active.Guides, v => { active.Guides = v; SceneView.RepaintAll(); Rebuild(); });

            root.Add(status);
        }

        private void AddToolButton(VisualElement parent, LevelEditingSession session, LevelEditTool tool, string iconName, string label, string tooltip)
        {
            var btn = StudioBrand.Button(label, () =>
            {
                session.EndStroke();
                session.Tool = tool;
                SceneView.RepaintAll();
                Rebuild();
            }, false, tooltip, LevelGizmos.Icon(iconName + "-16"));
            btn.AddToClassList("ttgs-button-compact");
            if (session.Tool == tool) btn.AddToClassList("ttgs-active");
            parent.Add(btn);
        }

        private static void AddAnnotationToggle(VisualElement parent, string label, string tooltip, bool value, Action<bool> onToggle)
        {
            var btn = StudioBrand.Button(label, () => onToggle(!value), false, tooltip);
            btn.AddToClassList("ttgs-mini-toggle");
            if (value) btn.AddToClassList("ttgs-active");
            parent.Add(btn);
        }

        private static string ShortString(string text, int length) =>
            string.IsNullOrEmpty(text) ? "Unnamed" :
            text.Length <= length ? text : text.Substring(0, length - 1) + "…";
    }
}
#endif
