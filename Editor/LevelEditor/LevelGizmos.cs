using TappyTale.EditorStudio;
using TappyTale.GameEditor.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TappyTale.LevelEditor
{
    internal static class LevelGizmos
    {
        private static readonly Color Warning = new Color32(255, 187, 112, 255);
        private static readonly Color Erase = new Color32(255, 135, 115, 255);
        private static readonly Vector3[] CellCorners = new Vector3[4];
        private static GUIStyle titleStyle;
        private static GUIStyle descriptionStyle;

        internal enum Badge { None, Arrival, Exit, Locked, Disabled, Missing, EditorOnly }

        internal static Texture2D Icon(string name) => StudioBrand.LoadGizmo(name);

        internal static GUIContent Control(string name, string text, string tooltip) =>
            new GUIContent(text, Icon(name + "-16"), tooltip);

        internal static GUIContent ToolControl(LevelEditTool tool)
        {
            return tool switch
            {
                LevelEditTool.Paint => Control("Paint", "Paint", "Paint with the active hotspot (2)"),
                LevelEditTool.Erase => Control("Erase", "Erase", "Erase placements (3)"),
                _ => Control("Select", "Select", "Select a placement (1 or Esc)")
            };
        }

        internal static Badge PlacementBadge(HotspotDefinition definition, HotspotPlacement placement)
        {
            if (definition == null) return Badge.Missing;
            if (!placement.enabled) return Badge.Disabled;
            if (!definition.spawnAtRuntime) return Badge.EditorOnly;
            if (definition is PlayerDefinition) return Badge.Arrival;
            if (definition is TriggerDefinition { action: TriggerAction.EndLevel }) return Badge.Exit;
            if (definition is InteractableDefinition interactable && !string.IsNullOrEmpty(interactable.RequiredKeyId))
                return Badge.Locked;
            return Badge.None;
        }

        internal static string BadgeLabel(Badge badge) => badge switch
        {
            Badge.Arrival => "Player arrival",
            Badge.Exit => "Level exit",
            Badge.Locked => "Requires a key",
            Badge.Disabled => "Disabled placement",
            Badge.Missing => "Missing hotspot definition",
            Badge.EditorOnly => "Editor preview only",
            _ => ""
        };

        internal static void DrawBadge(Rect rect, Badge badge)
        {
            var icon = badge == Badge.None ? null : Icon(badge.ToString());
            if (icon != null)
                GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit);
        }

        internal static void DrawHover(LevelDefinition level, Vector2Int cell, LevelEditTool tool, bool blocked)
        {
            Vector3 point = Lift(level, LevelEditingSession.CellPosition(level, cell.x, cell.y), 2);
            float half = level.cellSize * .46f;
            SetCellCorners(point, half);
            Color color = blocked || tool == LevelEditTool.Erase ? Erase
                : tool == LevelEditTool.Paint ? StudioBrand.Mandarin : StudioBrand.Paper;
            using (new Handles.DrawingScope(color))
            {
                var fill = color;
                fill.a = .14f;
                Handles.DrawSolidRectangleWithOutline(CellCorners, fill, color);
                if (blocked || tool == LevelEditTool.Erase) DrawCross(point, half * .53f);
                else if (tool == LevelEditTool.Paint)
                {
                    Handles.DrawLine(point - Vector3.right * half * .45f, point + Vector3.right * half * .45f, 2);
                    Handles.DrawLine(point - Vector3.forward * half * .45f, point + Vector3.forward * half * .45f, 2);
                }
            }
        }

        internal static void Draw(LevelEditingSession session, bool titles, bool descriptions, bool icons, bool guides, SceneView view)
        {
            var level = session.Level;
            var camera = view.camera;
            if (level == null || camera == null || !view.drawGizmos || Event.current.type != EventType.Repaint) return;

            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            CompareFunction previousDepth = Handles.zTest;
            Handles.zTest = CompareFunction.LessEqual;
            try
            {
                if (guides) DrawLevelGuides(level, camera);
                foreach (var placement in session.VisiblePlacements)
                {
                    if (!session.Contains(placement.x, placement.y)) continue;
                    var definition = session.Definition(placement);
                    var badge = PlacementBadge(definition, placement);
                    bool selected = placement == session.Selected;
                    Vector3 cell = LevelEditingSession.CellPosition(level, placement.x, placement.y);
                    float height = Mathf.Clamp(level.cellSize * .9f, .35f, 2.25f);
                    Vector3 labelAnchor = cell + Vector3.up * height;
                    Bounds visible = new Bounds(cell, new Vector3(level.cellSize, .04f, level.cellSize));
                    visible.Encapsulate(labelAnchor);
                    if (guides && selected && definition != null) visible.Encapsulate(cell + definition.worldOffset);
                    if (!GeometryUtility.TestPlanesAABB(planes, visible)) continue;

                    Color color = badge == Badge.Missing ? Warning : HotspotEditorStyle.Color(definition, placement);
                    DrawFootprint(level, cell, color, selected, badge);
                    if (guides && definition != null && (selected || badge == Badge.Arrival))
                        DrawFacing(level, cell, definition, placement, selected);
                    if (titles || descriptions || icons)
                        DrawAnnotation(camera, level, cell, labelAnchor, definition, placement, badge, color, selected, titles, descriptions, icons);
                }
            }
            finally { Handles.zTest = previousDepth; }
        }

        private static void DrawLevelGuides(LevelDefinition level, Camera camera)
        {
            float half = level.cellSize * .5f;
            Vector3 origin = Lift(level, level.origin);
            Vector3 min = origin - new Vector3(half, 0, half);
            Vector3 east = min + Vector3.right * (level.columns * level.cellSize);
            Vector3 north = min + Vector3.forward * (level.rows * level.cellSize);
            Vector3 far = east + north - min;
            using (new Handles.DrawingScope(StudioBrand.Rule))
            {
                Handles.DrawLine(min, east, 1.5f);
                Handles.DrawLine(east, far, 1.5f);
                Handles.DrawLine(far, north, 1.5f);
                Handles.DrawLine(north, min, 1.5f);
            }

            float axisLength = level.cellSize * .43f;
            using (new Handles.DrawingScope(StudioBrand.Mandarin))
            {
                Handles.DrawLine(origin, origin + Vector3.right * axisLength, 2);
                Handles.DrawLine(origin, origin + Vector3.forward * axisLength, 2);
            }
            DrawWorldIcon(camera, origin, "Origin", "Grid origin [0,0] · X right, Z forward");
        }

        private static void DrawFootprint(LevelDefinition level, Vector3 cell, Color color, bool selected, Badge badge)
        {
            Vector3 point = Lift(level, cell);
            float half = level.cellSize * .46f;
            SetCellCorners(point, half);
            Color outline = selected ? StudioBrand.Mandarin : color;
            color.a = selected ? .36f : badge == Badge.Disabled ? .13f : .23f;
            using (new Handles.DrawingScope(outline))
            {
                Handles.DrawSolidRectangleWithOutline(CellCorners, color, outline);
                if (selected)
                    for (int i = 0; i < CellCorners.Length; i++)
                        Handles.DrawLine(CellCorners[i], CellCorners[(i + 1) % CellCorners.Length], 2);
                if (badge == Badge.Disabled || badge == Badge.Missing) DrawCross(point, half * .55f);
            }
        }

        private static void DrawFacing(LevelDefinition level, Vector3 cell, HotspotDefinition definition, HotspotPlacement placement, bool selected)
        {
            Vector3 start = Lift(level, cell + definition.worldOffset);
            Vector3 direction = Quaternion.Euler(0, placement.rotationQuarterTurns * 90f, 0) * Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            float length = level.cellSize * .42f;
            Vector3 tip = start + direction * length;
            using (new Handles.DrawingScope(selected ? StudioBrand.Mandarin : StudioBrand.Paper))
            {
                if (selected && definition.worldOffset.sqrMagnitude > .000001f)
                    Handles.DrawDottedLine(Lift(level, cell), start, 4);
                Handles.DrawLine(start, tip, 2);
                Handles.DrawLine(tip, tip - direction * length * .35f + side * length * .22f, 2);
                Handles.DrawLine(tip, tip - direction * length * .35f - side * length * .22f, 2);
            }
        }

        private static void DrawAnnotation(Camera camera, LevelDefinition level, Vector3 cell, Vector3 anchor,
            HotspotDefinition definition, HotspotPlacement placement, Badge badge, Color color, bool selected,
            bool titles, bool descriptions, bool icons)
        {
            if (!TryProject(camera, anchor, out Vector2 point)) return;
            float cellWidth = Vector2.Distance(HandleUtility.WorldToGUIPoint(cell),
                HandleUtility.WorldToGUIPoint(cell + camera.transform.right * level.cellSize));
            bool detailed = selected || cellWidth >= 55;
            if (!detailed && (cellWidth < 18 || !icons)) return;

            titleStyle ??= new GUIStyle(EditorStyles.whiteBoldLabel) { font = StudioBrand.Body, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            descriptionStyle ??= new GUIStyle(EditorStyles.whiteMiniLabel) { font = StudioBrand.Body, wordWrap = true, clipping = TextClipping.Clip };
            string title = HotspotEditorStyle.Title(definition, placement);
            string status = BadgeLabel(badge);
            string description = definition != null ? definition.description : placement.definitionId;
            string details = selected && !string.IsNullOrEmpty(status)
                ? (string.IsNullOrEmpty(description) ? status : status + " · " + description)
                : description;
            bool showTitle = titles && detailed;
            float width = Mathf.Clamp(cellWidth, 110f, 230f);
            float descriptionHeight = detailed && descriptions && !string.IsNullOrEmpty(details)
                ? Mathf.Min(54, descriptionStyle.CalcHeight(new GUIContent(details), width - 14)) : 0;
            float headerHeight = showTitle || icons ? 23 : 0;
            if (headerHeight == 0 && descriptionHeight == 0) return;
            if (!showTitle && descriptionHeight == 0) width = 27;

            var box = new Rect(point.x - width / 2, point.y - headerHeight, width, headerHeight + descriptionHeight + 3);
            Handles.BeginGUI();
            try
            {
                EditorGUI.DrawRect(box, StudioBrand.Workshop);
                EditorGUI.DrawRect(new Rect(box.x, box.y, selected ? 3 : 2, box.height), selected ? StudioBrand.Mandarin : color);
                float left = box.x + 6;
                if (icons)
                {
                    bool showType = definition != null && (showTitle || badge == Badge.None);
                    var icon = showType ? HotspotEditorStyle.Icon(definition) : Icon(badge.ToString());
                    if (icon != null) GUI.DrawTexture(new Rect(left, box.y + 3, 17, 17), icon, ScaleMode.ScaleToFit);
                    left += 22;
                    if (showType && badge != Badge.None)
                    {
                        DrawBadge(new Rect(left, box.y + 3, 16, 16), badge);
                        left += 20;
                    }
                }
                if (showTitle) GUI.Label(new Rect(left, box.y + 1, box.xMax - left - 4, 22), title, titleStyle);
                if (descriptionHeight > 0) GUI.Label(new Rect(box.x + 7, box.y + headerHeight, width - 14, descriptionHeight), details, descriptionStyle);
                var tooltip = string.IsNullOrEmpty(status) ? title : title + " · " + status;
                GUI.Label(box, new GUIContent("", tooltip + (string.IsNullOrEmpty(description) ? "" : "\n" + description)));
            }
            finally { Handles.EndGUI(); }
        }

        internal static void DrawWorldIcon(Camera camera, Vector3 position, string iconName, string tooltip)
        {
            if (camera == null || !TryProject(camera, position, out Vector2 point)) return;
            var rect = new Rect(point.x - 10, point.y - 23, 20, 20);
            Handles.BeginGUI();
            try
            {
                var icon = Icon(iconName);
                if (icon != null) GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit);
                GUI.Label(rect, new GUIContent("", tooltip));
            }
            finally { Handles.EndGUI(); }
        }

        private static bool TryProject(Camera camera, Vector3 position, out Vector2 point)
        {
            point = default;
            if (Vector3.Dot(camera.transform.forward, position - camera.transform.position) <= camera.nearClipPlane) return false;
            point = HandleUtility.WorldToGUIPoint(position);
            return true;
        }

        private static Vector3 Lift(LevelDefinition level, Vector3 point, float multiplier = 1) =>
            point + Vector3.up * Mathf.Clamp(level.cellSize * .006f, .001f, .03f) * multiplier;

        private static void SetCellCorners(Vector3 point, float half)
        {
            CellCorners[0] = point + new Vector3(-half, 0, -half);
            CellCorners[1] = point + new Vector3(-half, 0, half);
            CellCorners[2] = point + new Vector3(half, 0, half);
            CellCorners[3] = point + new Vector3(half, 0, -half);
        }

        private static void DrawCross(Vector3 point, float size)
        {
            var a = new Vector3(size, 0, size);
            var b = new Vector3(size, 0, -size);
            Handles.DrawLine(point - a, point + a, 2);
            Handles.DrawLine(point - b, point + b, 2);
        }
    }
}
