#if UNITY_EDITOR
using TappyTale.EditorStudio;
using TappyTale.GameEditor.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TappyTale.LevelEditor
{
    public sealed class LevelGridView : VisualElement
    {
        public const string DragKey = "TappyTale.LevelEditor.Definition";

        private float cellSize = 64f;
        private LevelDefinition level;
        private GameDatabase database;
        private Vector2Int? hoveredCell;
        private bool pointerPainting;

        private readonly Label statsLabel;
        private readonly Label zoomLabel;
        private readonly ScrollView scrollView;
        private readonly VisualElement canvas;
        private readonly VisualElement overlayLayer;

        public LevelEditingSession Session { get; set; }

        public LevelGridView()
        {
            AddToClassList("ttgs-grid-root");
            focusable = true;

            var toolbar = new VisualElement();
            toolbar.AddToClassList("ttgs-grid-toolbar");

            statsLabel = StudioBrand.Label("0 × 0  ·  0 hotspots", "ttgs-toolbar-label", StudioBrand.Mono);
            toolbar.Add(statsLabel);

            var spacer = new VisualElement();
            spacer.AddToClassList("ttgs-toolbar-spacer");
            toolbar.Add(spacer);

            var zoomOut = StudioBrand.Button("−", () => SetCellSize(cellSize - 8f));
            zoomOut.AddToClassList("ttgs-button-compact");
            toolbar.Add(zoomOut);

            zoomLabel = StudioBrand.Label("100%", "ttgs-grid-zoom-label", StudioBrand.Mono);
            toolbar.Add(zoomLabel);

            var zoomIn = StudioBrand.Button("+", () => SetCellSize(cellSize + 8f));
            zoomIn.AddToClassList("ttgs-button-compact");
            toolbar.Add(zoomIn);

            var fitBtn = StudioBrand.Button("Fit", FitToViewport);
            fitBtn.AddToClassList("ttgs-button-compact");
            toolbar.Add(fitBtn);

            Add(toolbar);

            scrollView = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            scrollView.AddToClassList("ttgs-grid-scroll");

            canvas = new VisualElement();
            canvas.AddToClassList("ttgs-grid-canvas");
            canvas.generateVisualContent += OnGenerateGridContent;

            overlayLayer = new VisualElement();
            overlayLayer.pickingMode = PickingMode.Ignore;
            overlayLayer.style.position = Position.Absolute;
            overlayLayer.style.left = 0;
            overlayLayer.style.top = 0;
            overlayLayer.style.right = 0;
            overlayLayer.style.bottom = 0;
            canvas.Add(overlayLayer);

            scrollView.Add(canvas);
            Add(scrollView);

            var hint = StudioBrand.Label("Drag a hotspot to place  ·  Esc: select  ·  Right-click: actions", "ttgs-grid-hint", StudioBrand.Mono);
            Add(hint);

            RegisterCallbacks();
        }

        public void ResetView()
        {
            scrollView.scrollOffset = Vector2.zero;
        }

        public void Bind(LevelDefinition targetLevel, GameDatabase targetDatabase)
        {
            bool levelChanged = level != targetLevel;
            level = targetLevel;
            database = targetDatabase;
            if (levelChanged) ResetView();
            Refresh();
        }

        public void Refresh()
        {
            if (Session == null || level == null || database == null)
            {
                statsLabel.text = "No level selected";
                canvas.style.width = 0;
                canvas.style.height = 0;
                overlayLayer.Clear();
                return;
            }

            statsLabel.text = $"{level.columns} × {level.rows}  ·  {level.placements.Count} hotspots";
            zoomLabel.text = Mathf.RoundToInt(cellSize / 64f * 100f) + "%";

            float width = level.columns * cellSize + 2f;
            float height = level.rows * cellSize + 2f;
            canvas.style.width = width;
            canvas.style.height = height;

            RebuildOverlays();
            canvas.MarkDirtyRepaint();
        }

        private void SetCellSize(float size)
        {
            cellSize = Mathf.Clamp(size, 16f, 128f);
            Refresh();
        }

        private void FitToViewport()
        {
            if (level == null || level.columns < 1 || level.rows < 1) return;
            float vw = scrollView.contentViewport.resolvedStyle.width;
            float vh = scrollView.contentViewport.resolvedStyle.height;
            if (float.IsNaN(vw) || vw < 40f) vw = 400f;
            if (float.IsNaN(vh) || vh < 40f) vh = 300f;
            cellSize = Mathf.Clamp(Mathf.Min((vw - 16f) / level.columns, (vh - 16f) / level.rows), 8f, 128f);
            scrollView.scrollOffset = Vector2.zero;
            Refresh();
        }

        private void RebuildOverlays()
        {
            overlayLayer.Clear();
            if (Session == null || level == null) return;

            bool showIcons = cellSize >= 24f;
            bool showBadges = cellSize >= 38f;
            bool showTitles = cellSize >= 48f;

            foreach (var p in Session.VisiblePlacements)
            {
                if (p == null || !Session.Contains(p.x, p.y)) continue;
                var d = Session.Definition(p);
                var badge = LevelGizmos.PlacementBadge(d, p);

                var cellEl = new VisualElement();
                cellEl.AddToClassList("ttgs-grid-cell-overlay");
                cellEl.pickingMode = PickingMode.Ignore;
                cellEl.style.left = p.x * cellSize + 1f;
                cellEl.style.top = p.y * cellSize + 1f;
                cellEl.style.width = cellSize - 2f;
                cellEl.style.height = cellSize - 2f;

                if (showIcons)
                {
                    if (d == null)
                    {
                        var missingTex = LevelGizmos.Icon(badge.ToString());
                        if (missingTex != null)
                        {
                            var iconImg = new Image { image = missingTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                            iconImg.AddToClassList("ttgs-grid-cell-icon");
                            cellEl.Add(iconImg);
                        }
                    }
                    else
                    {
                        var iconTex = HotspotEditorStyle.Icon(d);
                        if (iconTex != null)
                        {
                            var iconImg = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                            iconImg.AddToClassList("ttgs-grid-cell-icon");
                            cellEl.Add(iconImg);
                        }

                        if (showBadges && badge != LevelGizmos.Badge.None)
                        {
                            var badgeTex = LevelGizmos.Icon(badge.ToString());
                            if (badgeTex != null)
                            {
                                var badgeImg = new Image { image = badgeTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                                badgeImg.AddToClassList("ttgs-grid-cell-badge");
                                cellEl.Add(badgeImg);
                            }
                        }
                    }
                }

                if (showTitles)
                {
                    var titleLabel = StudioBrand.Label(HotspotEditorStyle.Title(d, p), "ttgs-grid-cell-title", StudioBrand.Mono);
                    titleLabel.pickingMode = PickingMode.Ignore;
                    cellEl.Add(titleLabel);
                }

                overlayLayer.Add(cellEl);
            }
        }

        private void OnGenerateGridContent(MeshGenerationContext mgc)
        {
            if (Session == null || level == null) return;
            var painter = mgc.painter2D;

            float totalW = level.columns * cellSize + 2f;
            float totalH = level.rows * cellSize + 2f;

            // Grid backdrop
            painter.fillColor = StudioBrand.Workshop;
            painter.BeginPath();
            painter.MoveTo(new Vector2(0f, 0f));
            painter.LineTo(new Vector2(totalW, 0f));
            painter.LineTo(new Vector2(totalW, totalH));
            painter.LineTo(new Vector2(0f, totalH));
            painter.ClosePath();
            painter.Fill();

            // Draw cells
            for (int y = 0; y < level.rows; y++)
            {
                for (int x = 0; x < level.columns; x++)
                {
                    float rx = x * cellSize + 1f;
                    float ry = y * cellSize + 1f;
                    float rw = Mathf.Max(1f, cellSize - 2f);
                    float rh = Mathf.Max(1f, cellSize - 2f);

                    var p = Session.At(x, y);
                    var d = Session.Definition(p);
                    Color fill = p == null ? StudioBrand.Moss : HotspotEditorStyle.Color(d, p) * 0.65f;
                    fill.a = 1f;

                    painter.fillColor = fill;
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(rx, ry));
                    painter.LineTo(new Vector2(rx + rw, ry));
                    painter.LineTo(new Vector2(rx + rw, ry + rh));
                    painter.LineTo(new Vector2(rx, ry + rh));
                    painter.ClosePath();
                    painter.Fill();

                    if (p != null && p == Session.Selected)
                    {
                        painter.strokeColor = StudioBrand.Mandarin;
                        painter.lineWidth = 2.5f;
                        painter.BeginPath();
                        painter.MoveTo(new Vector2(rx + 1f, ry + 1f));
                        painter.LineTo(new Vector2(rx + rw - 1f, ry + 1f));
                        painter.LineTo(new Vector2(rx + rw - 1f, ry + rh - 1f));
                        painter.LineTo(new Vector2(rx + 1f, ry + rh - 1f));
                        painter.ClosePath();
                        painter.Stroke();
                    }
                    else if (hoveredCell.HasValue && hoveredCell.Value.x == x && hoveredCell.Value.y == y)
                    {
                        painter.strokeColor = Session.Tool == LevelEditTool.Erase ? new Color32(255, 135, 115, 255) : StudioBrand.Paper;
                        painter.lineWidth = 1.5f;
                        painter.BeginPath();
                        painter.MoveTo(new Vector2(rx + 1f, ry + 1f));
                        painter.LineTo(new Vector2(rx + rw - 1f, ry + 1f));
                        painter.LineTo(new Vector2(rx + rw - 1f, ry + rh - 1f));
                        painter.LineTo(new Vector2(rx + 1f, ry + rh - 1f));
                        painter.ClosePath();
                        painter.Stroke();
                    }
                }
            }
        }

        private void RegisterCallbacks()
        {
            RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape && Session != null)
                {
                    Session.Escape();
                    evt.StopPropagation();
                }
            });

            canvas.RegisterCallback<WheelEvent>(evt =>
            {
                if (evt.ctrlKey || evt.commandKey)
                {
                    SetCellSize(cellSize + (evt.delta.y < 0 ? 8f : -8f));
                    evt.StopPropagation();
                }
            });

            canvas.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (Session == null || level == null) return;
                if (evt.button != 0) return;

                Focus();
                if (TryGetCell(evt.localPosition, out int x, out int y))
                {
                    pointerPainting = true;
                    canvas.CapturePointer(evt.pointerId);
                    Session.Apply(x, y);
                    evt.StopPropagation();
                }
            });

            canvas.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (Session == null || level == null) return;

                if (TryGetCell(evt.localPosition, out int x, out int y))
                {
                    var next = new Vector2Int(x, y);
                    if (!hoveredCell.HasValue || hoveredCell.Value != next)
                    {
                        hoveredCell = next;
                        UpdateTooltipForCell(x, y);
                        canvas.MarkDirtyRepaint();
                    }

                    if (pointerPainting && canvas.HasPointerCapture(evt.pointerId))
                    {
                        Session.Apply(x, y);
                        evt.StopPropagation();
                    }
                }
                else if (hoveredCell.HasValue)
                {
                    hoveredCell = null;
                    canvas.tooltip = string.Empty;
                    canvas.MarkDirtyRepaint();
                }
            });

            canvas.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (pointerPainting && evt.button == 0)
                {
                    pointerPainting = false;
                    if (canvas.HasPointerCapture(evt.pointerId))
                        canvas.ReleasePointer(evt.pointerId);
                    Session?.EndStroke();
                    evt.StopPropagation();
                }
            });

            canvas.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (pointerPainting)
                {
                    pointerPainting = false;
                    Session?.EndStroke();
                }
            });

            canvas.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (hoveredCell.HasValue)
                {
                    hoveredCell = null;
                    canvas.tooltip = string.Empty;
                    canvas.MarkDirtyRepaint();
                }
            });

            canvas.RegisterCallback<DragUpdatedEvent>(evt =>
            {
                if (Session == null || database == null || level == null) return;
                var dropped = DroppedDefinition();
                if (dropped == null) return;

                if (TryGetCell(evt.localMousePosition, out int x, out int y))
                {
                    bool valid = database.FindHotspot(dropped.Id) == dropped;
                    DragAndDrop.visualMode = valid ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                    hoveredCell = new Vector2Int(x, y);
                    canvas.MarkDirtyRepaint();
                    evt.StopPropagation();
                }
            });

            canvas.RegisterCallback<DragPerformEvent>(evt =>
            {
                if (Session == null || database == null || level == null) return;
                var dropped = DroppedDefinition();
                if (dropped == null) return;

                if (TryGetCell(evt.localMousePosition, out int x, out int y))
                {
                    bool valid = database.FindHotspot(dropped.Id) == dropped;
                    if (valid)
                    {
                        DragAndDrop.AcceptDrag();
                        Session.Place(dropped, x, y);
                        DragAndDrop.SetGenericData(DragKey, null);
                    }
                    evt.StopPropagation();
                }
            });

            canvas.RegisterCallback<DragLeaveEvent>(_ =>
            {
                hoveredCell = null;
                canvas.MarkDirtyRepaint();
            });

            canvas.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                if (Session == null || level == null) return;
                if (!TryGetCell(evt.localMousePosition, out int x, out int y)) return;
                var placement = Session.At(x, y);
                if (placement != null)
                {
                    evt.menu.AppendAction("Select", _ => Session.Select(placement));
                    evt.menu.AppendAction("Delete", _ => Session.Remove(x, y));
                }
                else
                {
                    evt.menu.AppendAction("Empty cell", null, DropdownMenuAction.Status.Disabled);
                }
            }));
        }

        private bool TryGetCell(Vector2 localPos, out int x, out int y)
        {
            x = Mathf.FloorToInt(localPos.x / cellSize);
            y = Mathf.FloorToInt(localPos.y / cellSize);
            return Session != null && Session.Contains(x, y);
        }

        private void UpdateTooltipForCell(int x, int y)
        {
            var p = Session.At(x, y);
            if (p == null)
            {
                canvas.tooltip = $"Cell [{x}, {y}]";
                return;
            }
            var d = Session.Definition(p);
            var badge = LevelGizmos.PlacementBadge(d, p);
            string status = LevelGizmos.BadgeLabel(badge);
            canvas.tooltip = HotspotEditorStyle.Title(d, p)
                + $" [{x}, {y}]"
                + (string.IsNullOrEmpty(status) ? "" : "\n" + status)
                + "\n" + (d != null ? d.description : p.definitionId);
        }

        public static HotspotDefinition DroppedDefinition()
        {
            var definition = DragAndDrop.GetGenericData(DragKey) as HotspotDefinition;
            if (definition == null && DragAndDrop.objectReferences.Length > 0)
                definition = DragAndDrop.objectReferences[0] as HotspotDefinition;
            return definition;
        }
    }
}
#endif
