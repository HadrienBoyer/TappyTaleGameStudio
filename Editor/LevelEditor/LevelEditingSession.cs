#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TappyTale.EditorStudio;
using TappyTale.GameEditor.Data;
using UnityEditor;
using UnityEngine;

namespace TappyTale.LevelEditor
{
    public enum LevelEditTool { Select, Paint, Erase }

    /// <summary>One authoritative selection, brush and undo transaction for both editor surfaces.</summary>
    public sealed class LevelEditingSession
    {
        public GameDatabase Database { get; private set; }
        public LevelDefinition Level { get; private set; }
        public HotspotDefinition Brush;
        public LevelEditTool Tool;
        public string SelectedId { get; private set; }
        public Action Changed;
        public Action SelectionChanged;
        private readonly Dictionary<Vector2Int, HotspotPlacement> cells = new Dictionary<Vector2Int, HotspotPlacement>();
        private readonly Dictionary<string, HotspotDefinition> definitions = new Dictionary<string, HotspotDefinition>();
        private readonly HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
        private int undoGroup = -1;
        private Vector2Int? lastCell;
        public bool IsStroke => undoGroup >= 0;
        public HotspotPlacement Selected { get; private set; }
        internal Dictionary<Vector2Int, HotspotPlacement>.ValueCollection VisiblePlacements => cells.Values;

        public void Bind(GameDatabase database, LevelDefinition level)
        {
            if (Database == database && Level == level) return;
            EndStroke();
            Database = database; Level = level; SelectedId = null; Selected = null;
            Brush = null; Tool = LevelEditTool.Select;
            Refresh();
        }

        public void Refresh()
        {
            cells.Clear(); definitions.Clear(); Selected = null;
            if (Database != null)
                foreach (var definition in Database.AllHotspots()) definitions[definition.Id] = definition;
            if (Level != null)
                foreach (var placement in Level.placements)
                {
                    if (placement == null) continue;
                    cells[new Vector2Int(placement.x, placement.y)] = placement;
                    if (placement.id == SelectedId) Selected = placement;
                }
            if (Selected == null) SelectedId = null;
            if (Brush != null && !definitions.ContainsKey(Brush.Id)) { Brush = null; Tool = LevelEditTool.Select; }
            Changed?.Invoke();
        }

        public HotspotPlacement At(int x, int y) => cells.TryGetValue(new Vector2Int(x, y), out var p) ? p : null;
        public HotspotDefinition Definition(HotspotPlacement p) => p != null && !string.IsNullOrEmpty(p.definitionId) && definitions.TryGetValue(p.definitionId, out var d) ? d : null;
        public bool Contains(int x, int y) => Level != null && x >= 0 && y >= 0 && x < Level.columns && y < Level.rows;
        public void Select(HotspotPlacement p)
        {
            Selected = p; SelectedId = p == null ? null : p.id;
            SelectionChanged?.Invoke();
        }
        public void BeginStroke()
        {
            if (IsStroke || Level == null) return;
            Undo.IncrementCurrentGroup(); undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Tool == LevelEditTool.Erase ? "Erase Hotspots" : "Paint Hotspots");
            Undo.RegisterCompleteObjectUndo(Level, "Edit Level Grid"); visited.Clear(); lastCell = null;
        }
        public void EndStroke()
        {
            if (!IsStroke) return;
            Undo.CollapseUndoOperations(undoGroup); undoGroup = -1; visited.Clear(); lastCell = null;
        }
        public void Apply(int x, int y)
        {
            if (!Contains(x, y)) return;
            if (Tool == LevelEditTool.Select) { Select(At(x, y)); return; }
            if (Tool == LevelEditTool.Paint && Brush == null) return;
            BeginStroke();
            var target = new Vector2Int(x, y);
            var from = lastCell.HasValue ? lastCell.Value : target;
            int dx = Mathf.Abs(x - from.x), dy = Mathf.Abs(y - from.y);
            int sx = from.x < x ? 1 : -1, sy = from.y < y ? 1 : -1, error = dx - dy;
            while (true)
            {
                if (visited.Add(from))
                {
                    if (Tool == LevelEditTool.Erase) Remove(from.x, from.y);
                    else Place(Brush, from.x, from.y);
                }
                if (from == target) break;
                int twice = 2 * error;
                if (twice > -dy) { error -= dy; from.x += sx; }
                if (twice < dx) { error += dx; from.y += sy; }
            }
            lastCell = target;
        }
        public void Place(HotspotDefinition definition, int x, int y)
        {
            if (definition == null || !Contains(x, y) || Database == null || Database.FindHotspot(definition.Id) != definition) return;
            bool single = !IsStroke;
            if (single) BeginStroke();
            Level.placements.RemoveAll(p => p != null && p.x == x && p.y == y);
            var placement = new HotspotPlacement { x = x, y = y, definitionId = definition.Id };
            Level.placements.Add(placement); EditorUtility.SetDirty(Level);
            SelectedId = placement.id; Refresh(); SelectionChanged?.Invoke();
            if (single) EndStroke();
        }
        public void Remove(int x, int y)
        {
            if (!Contains(x, y) || At(x, y) == null) return;
            bool single = !IsStroke;
            if (single) BeginStroke();
            Level.placements.RemoveAll(p => p != null && p.x == x && p.y == y);
            EditorUtility.SetDirty(Level); Refresh(); SelectionChanged?.Invoke();
            if (single) EndStroke();
        }
        public void Escape() { EndStroke(); Tool = LevelEditTool.Select; SelectionChanged?.Invoke(); }
        public static Vector3 CellPosition(LevelDefinition level, int x, int y) => level.origin + new Vector3(x * level.cellSize, 0, y * level.cellSize);
        public static Vector2Int WorldToCell(LevelDefinition level, Vector3 world)
        {
            Vector3 p = world - level.origin;
            return new Vector2Int(Mathf.FloorToInt(p.x / level.cellSize + .5f), Mathf.FloorToInt(p.z / level.cellSize + .5f));
        }
    }

    public static class HotspotEditorStyle
    {
        public static Texture Icon(HotspotDefinition definition) => definition != null && definition.icon != null ? definition.icon : KindIcon(definition != null ? definition.Kind : HotspotKind.Trigger);
        public static Texture KindIcon(HotspotKind kind) => StudioBrand.Icon(kind switch
        {
            HotspotKind.Player => nameof(PlayerDefinition),
            HotspotKind.Enemy => nameof(EnemyDefinition),
            HotspotKind.Boss => nameof(BossDefinition),
            HotspotKind.Interactable => nameof(InteractableDefinition),
            HotspotKind.Pickable => nameof(PickableDefinition),
            _ => nameof(TriggerDefinition)
        });
        public static GUIContent Action(string label, string icon, string tooltip) => new GUIContent(label, EditorGUIUtility.IconContent(icon).image, tooltip);
        public static Color Color(HotspotDefinition definition, HotspotPlacement placement)
        {
            var color = definition == null ? new Color(.9f, .24f, .22f) : definition.editorColor;
            color.a = 1;
            return placement != null && !placement.enabled ? UnityEngine.Color.Lerp(color, UnityEngine.Color.gray, .75f) : color;
        }
        public static string Title(HotspotDefinition definition, HotspotPlacement placement) => !string.IsNullOrEmpty(placement.overrideLabel) ? placement.overrideLabel : definition != null ? definition.displayName : "Missing definition";
    }
}
#endif
