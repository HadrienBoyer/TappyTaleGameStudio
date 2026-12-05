#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using TappyTale.EditorStudio;
using TappyTale.GameEditor.Data;
using TappyTale.LevelEditor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace TappyTale.GameEditor
{
    /// <summary>
    /// 100% UI Toolkit dashboard for authoring ScriptableObject game data and grid-based levels.
    /// Zero Odin Inspector and zero IMGUI dependencies.
    /// </summary>
    public sealed class GameEditorWindow : EditorWindow
    {
        [SerializeField] private GameDatabase database;
        [SerializeField] private LevelDefinition currentLevel;
        [SerializeField] private HotspotDefinition currentHotspot;
        [SerializeField] private string sidebarSearch = "";
        [SerializeField] private string paletteSearch = "";
        [SerializeField] private int paletteFilter;
        [SerializeField] private bool scenePreview;

        private readonly LevelEditingSession session = new LevelEditingSession();
        private LevelSceneView sceneView;
        private int sourceDirtyHash;
        private HotspotPlacement selectedPlacement;
        private HotspotDefinition pendingDrag;
        private Vector2 pendingDragStart;

        // Top-level UI elements
        private ObjectField databaseField;
        private VisualElement dbActionsRow;
        private VisualElement crudRow;
        private Button duplicateBtn;
        private Button deleteBtn;
        private ToolbarSearchField sidebarSearchField;
        private TreeView sidebarTree;
        private VisualElement contentHost;

        // Level workspace elements
        private LevelGridView gridView;
        private VisualElement annotationsBar;
        private Button scenePreviewBtn;
        private Button removeBlockoutBtn;
        private Button toolSelectBtn;
        private Button toolPaintBtn;
        private Button toolEraseBtn;
        private Label brushLabel;
        private ScrollView paletteScroll;
        private VisualElement inspectorPane;

        // Tree model
        private enum NodeKind { Setup, Group, LevelOverview, Level, CategoryOverview, Asset, MapMarkersOverview }

        private sealed class TreeNode
        {
            public int Id;
            public string Label;
            public Texture Icon;
            public NodeKind Kind;
            public UnityEngine.Object Asset;
            public HotspotKind HotspotKind;
        }

        private readonly Dictionary<int, TreeNode> nodeById = new Dictionary<int, TreeNode>();
        private TreeNode selectedNode;
        private int nextNodeId;

        [MenuItem("Tools/Tappy Tale/Game Editor", false, 1)]
        public static void Open()
        {
            var window = GetWindow<GameEditorWindow>();
            window.titleContent = new GUIContent("Game Editor", StudioBrand.Mark);
            window.minSize = new Vector2(760, 500);
            window.Show();
        }

        private void OnEnable()
        {
            sceneView = new LevelSceneView(session) { Enabled = scenePreview };
            session.SelectionChanged = OnSessionSelectionChanged;
            session.Changed = OnSessionChanged;
            Undo.undoRedoPerformed += HandleUndo;
            EditorApplication.projectChanged += HandleProjectChanged;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= HandleUndo;
            EditorApplication.projectChanged -= HandleProjectChanged;
            sceneView?.Dispose();
            sceneView = null;
        }

        private void OnLostFocus()
        {
            session.EndStroke();
        }

        private void OnInspectorUpdate()
        {
            if (database == null || currentLevel == null) return;
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + EditorUtility.GetDirtyCount(database);
                hash = hash * 31 + EditorUtility.GetDirtyCount(currentLevel);
                hash = hash * 31 + currentLevel.placements.Count;
                foreach (var definition in database.AllHotspots())
                {
                    if (definition != null) hash = hash * 31 + EditorUtility.GetDirtyCount(definition);
                }
                if (sourceDirtyHash == hash) return;
                sourceDirtyHash = hash;
            }
            session.Refresh();
        }

        private void OnSessionSelectionChanged()
        {
            selectedPlacement = session.Selected;
            currentHotspot = selectedPlacement == null ? session.Brush : session.Definition(selectedPlacement);
            gridView?.Refresh();
            RefreshWorkspaceToolState();
            RebuildLevelInspector();
            SceneView.RepaintAll();
        }

        private void OnSessionChanged()
        {
            selectedPlacement = session.Selected;
            sceneView?.Invalidate();
            gridView?.Refresh();
            RefreshPaletteTiles();
            RefreshWorkspaceToolState();
        }

        private void HandleUndo()
        {
            session.Refresh();
            selectedPlacement = session.Selected;
            RebuildTree(preserveSelection: true);
            RebuildLevelInspector();
        }

        private void HandleProjectChanged()
        {
            session.Refresh();
            RebuildTree(preserveSelection: true);
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            StudioBrand.Apply(root);

            root.Add(StudioBrand.Header("Game Editor", "TAPPY TALE GAME STUDIO  /  02 AUTHOR"));
            BuildToolbars(root);

            var mainSplit = new TwoPaneSplitView(0, 235f, TwoPaneSplitViewOrientation.Horizontal);
            mainSplit.AddToClassList("ttgs-main-split");

            var sidebar = new VisualElement();
            sidebar.AddToClassList("ttgs-sidebar");

            sidebarSearchField = new ToolbarSearchField { value = sidebarSearch };
            sidebarSearchField.AddToClassList("ttgs-sidebar-search");
            sidebarSearchField.RegisterValueChangedCallback(evt =>
            {
                sidebarSearch = evt.newValue ?? "";
                RebuildTree(preserveSelection: true);
            });
            sidebar.Add(sidebarSearchField);

            sidebarTree = new TreeView
            {
                fixedItemHeight = 26f,
                selectionType = SelectionType.Single
            };
            sidebarTree.AddToClassList("ttgs-tree");
            sidebarTree.makeItem = MakeTreeItem;
            sidebarTree.bindItem = BindTreeItem;
            sidebarTree.selectionChanged += OnTreeSelectionChanged;
            sidebar.Add(sidebarTree);

            contentHost = new VisualElement();
            contentHost.AddToClassList("ttgs-content-host");

            mainSplit.Add(sidebar);
            mainSplit.Add(contentHost);
            root.Add(mainSplit);

            UpdateToolbarState();
            RebuildTree(preserveSelection: false);
        }

        private void BuildToolbars(VisualElement root)
        {
            // Row 1: Database picker & primary setup actions
            var row1 = new VisualElement();
            row1.AddToClassList("ttgs-toolbar");

            row1.Add(StudioBrand.Label("Database", "ttgs-toolbar-label", StudioBrand.Mono));

            databaseField = new ObjectField { objectType = typeof(GameDatabase), allowSceneObjects = false, value = database };
            databaseField.AddToClassList("ttgs-db-field");
            databaseField.RegisterValueChangedCallback(evt => SetDatabase(evt.newValue as GameDatabase));
            row1.Add(databaseField);

            row1.Add(StudioBrand.Button("New DB", () => SetDatabase(GameAssetUtility.Create<GameDatabase>("GameDatabase")), true, "Create a new GameDatabase"));
            row1.Add(StudioBrand.Button("Prototype Kit", () =>
            {
                var protoDb = PrototypeAssetGenerator.GenerateAll();
                if (protoDb != null) SetDatabase(protoDb);
            }, false, "Generate prefabs, materials, textures, SFX, VFX and a playable scene"));
            row1.Add(StudioBrand.Button("Start", StartWindow.Open, false, "Open the project checklist and manuals"));
            root.Add(row1);

            // Row 2: Database utilities
            dbActionsRow = new VisualElement();
            dbActionsRow.AddToClassList("ttgs-toolbar");
            dbActionsRow.Add(StudioBrand.Button("Link Prefabs", () =>
            {
                if (database == null) return;
                PrototypeAssetGenerator.LinkPrototypeAssetsToDatabase(database);
                session.Refresh();
                RebuildTree(preserveSelection: true);
            }, false, "Assign generated prototype prefabs and icons to hotspots missing visuals"));
            dbActionsRow.Add(StudioBrand.Button("Check DB", RunDatabaseIntegrityCheck, false, "Validate database integrity (duplicates, bounds, prefabs, player count)"));
            dbActionsRow.Add(StudioBrand.Button("Save", AssetDatabase.SaveAssets, false, "Save all game assets"));
            dbActionsRow.Add(StudioBrand.Button("JSON ↓", Export, false, "Export game data as JSON"));
            dbActionsRow.Add(StudioBrand.Button("JSON ↑", Import, false, "Merge game data from JSON"));
            root.Add(dbActionsRow);

            // Row 3: Asset creation & CRUD
            crudRow = new VisualElement();
            crudRow.AddToClassList("ttgs-toolbar");
            crudRow.Add(StudioBrand.Button("+ Level", CreateLevel, true, "Create a level"));
            crudRow.Add(StudioBrand.Button("+ Hotspot", ShowCreateHotspotMenu, false, "Create a hotspot definition"));
            crudRow.Add(StudioBrand.Button("+ Item", () => AddItem(GameAssetUtility.Create<ItemDefinition>("Item")), false, "Create an item definition"));
            duplicateBtn = StudioBrand.Button("Duplicate", DuplicateSelected, false, "Duplicate the selected asset");
            deleteBtn = StudioBrand.Button("Delete", DeleteSelected, false, "Delete the selected asset");
            deleteBtn.AddToClassList("ttgs-danger");
            crudRow.Add(duplicateBtn);
            crudRow.Add(deleteBtn);
            root.Add(crudRow);
        }

        private void UpdateToolbarState()
        {
            if (databaseField != null) databaseField.SetValueWithoutNotify(database);
            if (dbActionsRow != null) dbActionsRow.SetEnabled(database != null);
            if (crudRow != null) crudRow.style.display = database != null ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateCrudButtonState();
        }

        private void UpdateCrudButtonState()
        {
            bool canEdit = selectedNode != null && (selectedNode.Asset is LevelDefinition || selectedNode.Asset is HotspotDefinition || selectedNode.Asset is ItemDefinition);
            duplicateBtn?.SetEnabled(canEdit);
            deleteBtn?.SetEnabled(canEdit);
        }

        private void SetDatabase(GameDatabase value)
        {
            session.Bind(value, null);
            sceneView?.Clear();
            database = value;
            sourceDirtyHash = 0;
            currentLevel = null;
            currentHotspot = null;
            selectedPlacement = null;
            selectedNode = null;
            UpdateToolbarState();
            RebuildTree(preserveSelection: false);
        }

        #region Sidebar Tree

        private VisualElement MakeTreeItem()
        {
            var row = new VisualElement();
            row.AddToClassList("ttgs-tree-item");
            var icon = new Image { scaleMode = ScaleMode.ScaleToFit, name = "icon" };
            icon.AddToClassList("ttgs-tree-icon");
            var label = new Label { name = "label" };
            label.AddToClassList("ttgs-tree-label");
            row.Add(icon);
            row.Add(label);
            return row;
        }

        private void BindTreeItem(VisualElement element, int index)
        {
            var node = sidebarTree.GetItemDataForIndex<TreeNode>(index);
            if (node == null) return;
            var icon = element.Q<Image>("icon");
            var label = element.Q<Label>("label");
            icon.image = node.Icon;
            icon.style.display = node.Icon != null ? DisplayStyle.Flex : DisplayStyle.None;
            label.text = node.Label;
        }

        private TreeViewItemData<TreeNode> MakeNode(string label, Texture icon, NodeKind kind,
            UnityEngine.Object asset = null, HotspotKind hotspotKind = default, List<TreeViewItemData<TreeNode>> children = null)
        {
            int id = ++nextNodeId;
            var node = new TreeNode
            {
                Id = id,
                Label = label,
                Icon = icon,
                Kind = kind,
                Asset = asset,
                HotspotKind = hotspotKind
            };
            nodeById[id] = node;
            return children != null && children.Count > 0
                ? new TreeViewItemData<TreeNode>(id, node, children)
                : new TreeViewItemData<TreeNode>(id, node);
        }

        private bool MatchesSearch(string text) =>
            string.IsNullOrWhiteSpace(sidebarSearch) ||
            (!string.IsNullOrEmpty(text) && text.IndexOf(sidebarSearch, StringComparison.OrdinalIgnoreCase) >= 0);

        private void RebuildTree(bool preserveSelection)
        {
            if (sidebarTree == null) return;

            UnityEngine.Object previousAsset = preserveSelection ? selectedNode?.Asset : null;
            NodeKind? previousKind = preserveSelection ? selectedNode?.Kind : null;
            HotspotKind previousHotspotKind = preserveSelection && selectedNode != null ? selectedNode.HotspotKind : default;

            nodeById.Clear();
            nextNodeId = 0;
            var roots = new List<TreeViewItemData<TreeNode>>();

            if (database == null)
            {
                roots.Add(MakeNode("Setup", StudioBrand.Icon("Setup"), NodeKind.Setup));
            }
            else
            {
                // LEVELS
                var levelChildren = new List<TreeViewItemData<TreeNode>>();
                for (int i = 0; i < database.levels.Count; i++)
                {
                    var lvl = database.levels[i];
                    if (lvl == null) continue;
                    string label = $"{i + 1:00}  {lvl.displayName}";
                    if (MatchesSearch(label) || MatchesSearch(lvl.name))
                        levelChildren.Add(MakeNode(label, StudioBrand.Icon(nameof(LevelDefinition)), NodeKind.Level, lvl));
                }
                if (string.IsNullOrWhiteSpace(sidebarSearch) || levelChildren.Count > 0)
                    roots.Add(MakeNode("LEVELS", StudioBrand.Icon("Levels"), NodeKind.LevelOverview, children: levelChildren));

                // Characters
                var charChildren = new List<TreeViewItemData<TreeNode>>();
                AddHotspotCategory(charChildren, "Players", HotspotKind.Player);
                AddHotspotCategory(charChildren, "Enemies", HotspotKind.Enemy);
                AddHotspotCategory(charChildren, "Bosses", HotspotKind.Boss);
                if (string.IsNullOrWhiteSpace(sidebarSearch) || charChildren.Count > 0)
                    roots.Add(MakeNode("Characters", StudioBrand.Icon("Characters"), NodeKind.Group, children: charChildren));

                // Items
                var itemChildren = new List<TreeViewItemData<TreeNode>>();
                AddHotspotCategory(itemChildren, "Pickups", HotspotKind.Pickable);
                var catalogItems = new List<TreeViewItemData<TreeNode>>();
                foreach (var item in database.items.Where(it => it != null))
                {
                    string label = $"{item.displayName} [{item.Id}]";
                    if (MatchesSearch(label))
                        catalogItems.Add(MakeNode(label, StudioBrand.Icon(nameof(ItemDefinition)), NodeKind.Asset, item));
                }
                if (string.IsNullOrWhiteSpace(sidebarSearch) || catalogItems.Count > 0)
                    itemChildren.Add(MakeNode("Catalog", StudioBrand.Icon(nameof(ItemDefinition)), NodeKind.Group, children: catalogItems));
                if (string.IsNullOrWhiteSpace(sidebarSearch) || itemChildren.Count > 0)
                    roots.Add(MakeNode("Items", StudioBrand.Icon("Items"), NodeKind.Group, children: itemChildren));

                // World
                var worldChildren = new List<TreeViewItemData<TreeNode>>();
                AddHotspotCategory(worldChildren, "Interactables", HotspotKind.Interactable);
                AddHotspotCategory(worldChildren, "Triggers", HotspotKind.Trigger);
                if (string.IsNullOrWhiteSpace(sidebarSearch) || worldChildren.Count > 0)
                    roots.Add(MakeNode("World", StudioBrand.Icon("World"), NodeKind.Group, children: worldChildren));

                // Feedback
                var feedbackChildren = new List<TreeViewItemData<TreeNode>>();
                AddFeedbackCategory<AudioCueSO>(feedbackChildren, "Audio");
                AddFeedbackCategory<FeedbackCueSO>(feedbackChildren, "Cues");
                AddFeedbackCategory<PrototypeFeedbackPaletteSO>(feedbackChildren, "Palettes");
                AddMapMarkersCategory(feedbackChildren);
                if (string.IsNullOrWhiteSpace(sidebarSearch) || feedbackChildren.Count > 0)
                    roots.Add(MakeNode("Feedback", StudioBrand.Icon("Feedback"), NodeKind.Group, children: feedbackChildren));

                // DATABASE
                if (MatchesSearch("DATABASE") || MatchesSearch(database.name))
                    roots.Add(MakeNode("DATABASE", StudioBrand.Icon(nameof(GameDatabase)), NodeKind.Asset, database));
            }

            sidebarTree.SetRootItems(roots);
            sidebarTree.Rebuild();
            sidebarTree.ExpandAll();

            // Restore selection or pick default
            int targetId = -1;
            if (previousAsset != null)
            {
                var match = nodeById.Values.FirstOrDefault(n => n.Asset == previousAsset);
                if (match != null) targetId = match.Id;
            }
            if (targetId < 0 && previousKind.HasValue)
            {
                var match = nodeById.Values.FirstOrDefault(n => n.Kind == previousKind.Value &&
                    (previousKind.Value != NodeKind.CategoryOverview || n.HotspotKind == previousHotspotKind));
                if (match != null) targetId = match.Id;
            }
            if (targetId < 0 && currentLevel != null)
            {
                var match = nodeById.Values.FirstOrDefault(n => n.Asset == currentLevel);
                if (match != null) targetId = match.Id;
            }
            if (targetId < 0 && roots.Count > 0)
            {
                targetId = roots[0].id;
            }

            if (targetId > 0)
            {
                sidebarTree.SetSelectionById(targetId);
                if (nodeById.TryGetValue(targetId, out var node))
                {
                    selectedNode = node;
                    RenderSelectedNode();
                }
            }
            else
            {
                selectedNode = null;
                RenderSelectedNode();
            }
        }

        private void AddHotspotCategory(List<TreeViewItemData<TreeNode>> parent, string title, HotspotKind kind)
        {
            var children = new List<TreeViewItemData<TreeNode>>();
            foreach (var def in database.AllHotspots().Where(h => h != null && h.Kind == kind))
            {
                string shortId = string.IsNullOrEmpty(def.Id) ? "—" : def.Id.Substring(0, Math.Min(5, def.Id.Length));
                string label = $"{def.displayName}  [{shortId}]";
                if (MatchesSearch(label) || MatchesSearch(title))
                    children.Add(MakeNode(label, StudioBrand.Icon(def.GetType().Name), NodeKind.Asset, def, kind));
            }
            if (string.IsNullOrWhiteSpace(sidebarSearch) || children.Count > 0 || MatchesSearch(title))
                parent.Add(MakeNode(title, HotspotEditorStyle.KindIcon(kind), NodeKind.CategoryOverview, hotspotKind: kind, children: children));
        }

        private void AddFeedbackCategory<T>(List<TreeViewItemData<TreeNode>> parent, string title) where T : ScriptableObject
        {
            Texture icon = StudioBrand.Icon(typeof(T).Name);
            var children = new List<TreeViewItemData<TreeNode>>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                T asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset == null) continue;
                string label = $"{asset.name} [{guid.Substring(0, Math.Min(5, guid.Length))}]";
                if (MatchesSearch(label) || MatchesSearch(title))
                    children.Add(MakeNode(label, icon, NodeKind.Asset, asset));
            }
            if (string.IsNullOrWhiteSpace(sidebarSearch) || children.Count > 0 || MatchesSearch(title))
                parent.Add(MakeNode(title, icon, NodeKind.Group, children: children));
        }

        private void AddMapMarkersCategory(List<TreeViewItemData<TreeNode>> parent)
        {
            Texture icon = StudioBrand.Icon(nameof(LevelDefinition));
            var children = new List<TreeViewItemData<TreeNode>>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(PrototypeMapMarkersSO), new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<PrototypeMapMarkersSO>(path);
                if (asset == null) continue;
                string label = $"{asset.name} [{guid.Substring(0, Math.Min(5, guid.Length))}]";
                if (MatchesSearch(label) || MatchesSearch("Map Markers"))
                    children.Add(MakeNode(label, icon, NodeKind.Asset, asset));
            }
            if (string.IsNullOrWhiteSpace(sidebarSearch) || children.Count > 0 || MatchesSearch("Map Markers"))
                parent.Add(MakeNode("Map Markers", icon, NodeKind.MapMarkersOverview, children: children));
        }

        private void OnTreeSelectionChanged(IEnumerable<object> items)
        {
            selectedNode = items?.FirstOrDefault() as TreeNode;
            UpdateCrudButtonState();
            RenderSelectedNode();
        }

        private void SelectAsset(UnityEngine.Object asset)
        {
            RebuildTree(preserveSelection: false);
            if (asset == null) return;
            var match = nodeById.Values.FirstOrDefault(n => n.Asset == asset);
            if (match != null)
            {
                sidebarTree.SetSelectionById(match.Id);
                selectedNode = match;
                UpdateCrudButtonState();
                RenderSelectedNode();
            }
        }

        #endregion

        #region Content Views

        private void RenderSelectedNode()
        {
            if (contentHost == null) return;
            contentHost.Clear();
            gridView = null;
            inspectorPane = null;
            UpdateCrudButtonState();

            if (selectedNode == null || database == null || selectedNode.Kind == NodeKind.Setup)
            {
                BuildSetupPage();
                return;
            }

            switch (selectedNode.Kind)
            {
                case NodeKind.LevelOverview:
                    BuildOverviewCard("Levels",
                        "Choose a level in the left sidebar to open its 2D grid and Scene Preview, or create a new level.",
                        "+ Create Level", CreateLevel);
                    break;

                case NodeKind.CategoryOverview:
                    var kind = selectedNode.HotspotKind;
                    BuildOverviewCard($"{kind} Definitions",
                        $"Author reusable {kind} ScriptableObject assets and drag them onto any level grid.",
                        $"+ Create {kind}", () => CreateHotspot(kind));
                    break;

                case NodeKind.MapMarkersOverview:
                    BuildOverviewCard("Map Markers",
                        "Assign a map marker profile to the prototype feedback palette. Each marker can use a ground outline or a custom VFX prefab.",
                        "+ Create Map Marker Profile", CreateMapMarkerProfile);
                    break;

                case NodeKind.Level:
                    if (selectedNode.Asset is LevelDefinition level)
                        BuildLevelWorkspace(level);
                    break;

                case NodeKind.Asset:
                    if (selectedNode.Asset != null)
                        BuildAssetInspectorPage(selectedNode.Asset);
                    break;

                default:
                    BuildOverviewCard(selectedNode.Label,
                        "Expand this category in the sidebar to inspect or edit individual assets.");
                    break;
            }
        }

        private void BuildSetupPage()
        {
            BuildOverviewCard("Get Started",
                "Assign a GameDatabase in the toolbar above, create one with New DB, or generate a playable scene with Prototype Kit.",
                "Find Database in Project", () =>
                {
                    string guid = AssetDatabase.FindAssets("t:GameDatabase").FirstOrDefault();
                    if (!string.IsNullOrEmpty(guid))
                        SetDatabase(AssetDatabase.LoadAssetAtPath<GameDatabase>(AssetDatabase.GUIDToAssetPath(guid)));
                    else
                        EditorUtility.DisplayDialog("Find Database", "No GameDatabase asset was found in the project. Click New DB or Prototype Kit.", "OK");
                });
        }

        private void BuildOverviewCard(string title, string description, string buttonLabel = null, Action onClick = null)
        {
            var page = new VisualElement();
            page.AddToClassList("ttgs-overview-page");

            var card = new VisualElement();
            card.AddToClassList("ttgs-overview-card");
            card.Add(StudioBrand.Label(title, "ttgs-overview-title", StudioBrand.Heading));
            card.Add(StudioBrand.Label(description, "ttgs-overview-body"));

            if (!string.IsNullOrEmpty(buttonLabel) && onClick != null)
            {
                var row = new VisualElement();
                row.AddToClassList("ttgs-row");
                row.Add(StudioBrand.Button(buttonLabel, onClick, true));
                card.Add(row);
            }

            page.Add(card);
            contentHost.Add(page);
        }

        private void BuildAssetInspectorPage(UnityEngine.Object asset)
        {
            var banner = new VisualElement();
            banner.AddToClassList("ttgs-inspector-banner");

            Texture iconTex = asset is HotspotDefinition h ? HotspotEditorStyle.Icon(h) : StudioBrand.Icon(asset.GetType().Name);
            if (iconTex != null)
            {
                var img = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit };
                img.AddToClassList("ttgs-inspector-banner-icon");
                banner.Add(img);
            }

            var copy = new VisualElement();
            string title = asset switch
            {
                HotspotDefinition hd when !string.IsNullOrEmpty(hd.displayName) => hd.displayName,
                ItemDefinition id when !string.IsNullOrEmpty(id.displayName) => id.displayName,
                LevelDefinition ld when !string.IsNullOrEmpty(ld.displayName) => ld.displayName,
                _ => asset.name
            };
            copy.Add(StudioBrand.Label(title, "ttgs-inspector-banner-title", StudioBrand.Heading));
            copy.Add(StudioBrand.Label(asset.GetType().Name, "ttgs-inspector-banner-sub", StudioBrand.Mono));
            banner.Add(copy);
            contentHost.Add(banner);

            var scroll = new ScrollView();
            scroll.AddToClassList("ttgs-inspector-scroll");
            var inspector = new InspectorElement(asset);
            scroll.Add(inspector);
            contentHost.Add(scroll);
        }

        #endregion

        #region Level Workspace

        private void BuildLevelWorkspace(LevelDefinition level)
        {
            session.Bind(database, level);
            if (currentLevel != level)
            {
                currentLevel = level;
                selectedPlacement = null;
                currentHotspot = null;
            }

            var split = new TwoPaneSplitView(1, 310f, TwoPaneSplitViewOrientation.Horizontal);
            split.AddToClassList("ttgs-workspace-split");

            var leftPane = new VisualElement();
            leftPane.AddToClassList("ttgs-workspace-left");

            // Level bar
            var levelBar = new VisualElement();
            levelBar.AddToClassList("ttgs-level-bar");
            levelBar.Add(StudioBrand.Label($"{level.displayName}   ·   {level.columns} × {level.rows}", "ttgs-level-title", StudioBrand.Heading));
            var levelSettingsBtn = StudioBrand.Button("Level Settings", () =>
            {
                session.Select(null);
                selectedPlacement = null;
                currentHotspot = null;
                RebuildLevelInspector();
            });
            levelSettingsBtn.AddToClassList("ttgs-button-compact");
            levelBar.Add(levelSettingsBtn);
            leftPane.Add(levelBar);

            // Scene tools bar
            var sceneBar = new VisualElement();
            sceneBar.AddToClassList("ttgs-toolbar");
            scenePreviewBtn = StudioBrand.Button("Scene Preview", () =>
            {
                scenePreview = !scenePreview;
                if (sceneView != null) sceneView.Enabled = scenePreview;
                RefreshWorkspaceToolState();
            }, false, "Edit this grid in the Scene view");
            sceneBar.Add(scenePreviewBtn);

            sceneBar.Add(StudioBrand.Button("Frame Grid", () =>
            {
                scenePreview = true;
                if (sceneView != null)
                {
                    sceneView.Enabled = true;
                    sceneView.Frame();
                }
                RefreshWorkspaceToolState();
            }, false, "Frame the level grid in Scene view", LevelGizmos.Icon("Frame-16")));

            sceneBar.Add(StudioBrand.Button("Generate/Update Blockout", () =>
            {
                using (var builder = new LevelBlockoutBuilder()) builder.Generate(database, currentLevel);
                sceneView?.Invalidate();
                RefreshWorkspaceToolState();
            }, false, "Save an editor-only visual blockout in the active scene"));

            removeBlockoutBtn = StudioBrand.Button("Remove Blockout", () =>
            {
                LevelBlockoutBuilder.Remove(database, currentLevel);
                sceneView?.Invalidate();
                RefreshWorkspaceToolState();
            }, false, "Remove the generated blockout from the active scene");
            sceneBar.Add(removeBlockoutBtn);
            leftPane.Add(sceneBar);

            // Scene annotations bar
            annotationsBar = new VisualElement();
            annotationsBar.AddToClassList("ttgs-annotations-bar");
            annotationsBar.Add(StudioBrand.Label("Scene annotations:", "ttgs-toolbar-label", StudioBrand.Mono));
            AddAnnotationToggle(annotationsBar, "Titles", sceneView != null && sceneView.Titles, v => { if (sceneView != null) { sceneView.Titles = v; sceneView.Invalidate(); } });
            AddAnnotationToggle(annotationsBar, "Descriptions", sceneView != null && sceneView.Descriptions, v => { if (sceneView != null) { sceneView.Descriptions = v; sceneView.Invalidate(); } });
            AddAnnotationToggle(annotationsBar, "Icons", sceneView != null && sceneView.Icons, v => { if (sceneView != null) { sceneView.Icons = v; sceneView.Invalidate(); } });
            AddAnnotationToggle(annotationsBar, "Guides", sceneView != null && sceneView.Guides, v => { if (sceneView != null) { sceneView.Guides = v; sceneView.Invalidate(); } });
            leftPane.Add(annotationsBar);

            // Palette section
            BuildPaletteSection(leftPane);

            // Level Grid View
            gridView = new LevelGridView { Session = session };
            gridView.Bind(level, database);
            leftPane.Add(gridView);

            // Right Inspector Pane
            inspectorPane = new VisualElement();
            inspectorPane.AddToClassList("ttgs-inspector-pane");

            split.Add(leftPane);
            split.Add(inspectorPane);
            contentHost.Add(split);

            RefreshWorkspaceToolState();
            RefreshPaletteTiles();
            RebuildLevelInspector();
        }

        private static void AddAnnotationToggle(VisualElement parent, string label, bool initial, Action<bool> onChange)
        {
            var toggle = new Toggle(label) { value = initial };
            toggle.RegisterValueChangedCallback(evt => onChange(evt.newValue));
            parent.Add(toggle);
        }

        private void BuildPaletteSection(VisualElement parent)
        {
            var section = new VisualElement();
            section.AddToClassList("ttgs-palette-section");

            var controls = new VisualElement();
            controls.AddToClassList("ttgs-palette-controls");

            toolSelectBtn = StudioBrand.Button("Select", () => SetTool(LevelEditTool.Select), false, "Select a placement (1 or Esc)", LevelGizmos.Icon("Select-16"));
            toolSelectBtn.AddToClassList("ttgs-button-compact");
            toolPaintBtn = StudioBrand.Button("Paint", () => SetTool(LevelEditTool.Paint), false, "Paint with the active hotspot (2)", LevelGizmos.Icon("Paint-16"));
            toolPaintBtn.AddToClassList("ttgs-button-compact");
            toolEraseBtn = StudioBrand.Button("Erase", () => SetTool(LevelEditTool.Erase), false, "Erase placements (3)", LevelGizmos.Icon("Erase-16"));
            toolEraseBtn.AddToClassList("ttgs-button-compact");

            controls.Add(toolSelectBtn);
            controls.Add(toolPaintBtn);
            controls.Add(toolEraseBtn);

            var spacer = new VisualElement();
            spacer.AddToClassList("ttgs-toolbar-spacer");
            controls.Add(spacer);

            brushLabel = StudioBrand.Label("Choose a hotspot", "ttgs-brush-label", StudioBrand.Mono);
            brushLabel.tooltip = "Click a tile to choose a persistent brush; Esc returns to selection.";
            controls.Add(brushLabel);
            section.Add(controls);

            var filterRow = new VisualElement();
            filterRow.AddToClassList("ttgs-palette-filter-row");

            var search = new ToolbarSearchField { value = paletteSearch };
            search.AddToClassList("ttgs-palette-search");
            search.RegisterValueChangedCallback(evt =>
            {
                paletteSearch = evt.newValue ?? "";
                RefreshPaletteTiles();
            });
            filterRow.Add(search);

            var choices = new List<string> { "All types", "Player", "Enemy", "Boss", "Interactable", "Pickable", "Trigger" };
            var kindPopup = new PopupField<string>(choices, Mathf.Clamp(paletteFilter, 0, choices.Count - 1));
            kindPopup.AddToClassList("ttgs-palette-kind");
            kindPopup.RegisterValueChangedCallback(evt =>
            {
                paletteFilter = choices.IndexOf(evt.newValue);
                RefreshPaletteTiles();
            });
            filterRow.Add(kindPopup);
            section.Add(filterRow);

            paletteScroll = new ScrollView(ScrollViewMode.Horizontal);
            paletteScroll.AddToClassList("ttgs-palette-scroll");
            section.Add(paletteScroll);

            parent.Add(section);
        }

        private void SetTool(LevelEditTool tool)
        {
            if (session.Tool == tool) return;
            session.EndStroke();
            session.Tool = tool;
            RefreshWorkspaceToolState();
            sceneView?.Invalidate();
        }

        private void RefreshWorkspaceToolState()
        {
            if (scenePreviewBtn != null)
                scenePreviewBtn.EnableInClassList("ttgs-active", scenePreview);
            if (annotationsBar != null)
                annotationsBar.style.display = scenePreview ? DisplayStyle.Flex : DisplayStyle.None;
            if (removeBlockoutBtn != null)
                removeBlockoutBtn.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode && LevelBlockoutBuilder.Find(database, currentLevel) != null);

            toolSelectBtn?.EnableInClassList("ttgs-active", session.Tool == LevelEditTool.Select);
            toolPaintBtn?.EnableInClassList("ttgs-active", session.Tool == LevelEditTool.Paint);
            toolEraseBtn?.EnableInClassList("ttgs-active", session.Tool == LevelEditTool.Erase);

            if (brushLabel != null)
                brushLabel.text = session.Brush != null ? "Brush: " + session.Brush.displayName : "Choose a hotspot";
        }

        private void RefreshPaletteTiles()
        {
            if (paletteScroll == null || database == null) return;
            paletteScroll.Clear();

            var definitions = database.AllHotspots().Where(d =>
                d != null &&
                (paletteFilter == 0 || (int)d.Kind == paletteFilter - 1) &&
                (string.IsNullOrEmpty(paletteSearch) || (d.displayName ?? "").IndexOf(paletteSearch, StringComparison.OrdinalIgnoreCase) >= 0))
                .ToList();

            if (definitions.Count == 0)
            {
                paletteScroll.Add(StudioBrand.Label("No hotspots match. Clear filters or create a hotspot.", "ttgs-palette-empty"));
                return;
            }

            foreach (var definition in definitions)
            {
                var captured = definition;
                var tile = new VisualElement();
                tile.AddToClassList("ttgs-palette-tile");
                if (session.Brush == captured) tile.AddToClassList("ttgs-palette-tile-active");
                tile.tooltip = $"{captured.displayName} · {captured.Kind}\n{captured.description}";

                var iconTex = HotspotEditorStyle.Icon(captured);
                if (iconTex != null)
                {
                    var icon = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("ttgs-palette-tile-icon");
                    tile.Add(icon);
                }

                var nameLbl = StudioBrand.Label(ShortName(captured.displayName, 13), "ttgs-palette-tile-name");
                nameLbl.pickingMode = PickingMode.Ignore;
                tile.Add(nameLbl);

                var colorBar = new VisualElement { pickingMode = PickingMode.Ignore };
                colorBar.AddToClassList("ttgs-palette-tile-bar");
                Color c = captured.editorColor;
                c.a = 1f;
                colorBar.style.backgroundColor = c;
                tile.Add(colorBar);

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
                        currentHotspot = captured;
                        selectedPlacement = null;
                        pendingDrag = null;
                        RefreshPaletteTiles();
                        RefreshWorkspaceToolState();
                        RebuildLevelInspector();
                    }
                });

                paletteScroll.Add(tile);
            }
        }

        private void RebuildLevelInspector()
        {
            if (inspectorPane == null || currentLevel == null) return;
            inspectorPane.Clear();

            bool hasPlacement = selectedPlacement != null && currentLevel.placements.Contains(selectedPlacement);
            string headerTitle;
            string subtitle;
            Texture icon;
            string metaLine;

            if (hasPlacement)
            {
                headerTitle = "PLACEMENT INSPECTOR";
                HotspotDefinition def = currentHotspot != null ? currentHotspot : session.Definition(selectedPlacement);
                if (def != null)
                {
                    subtitle = $"{HotspotEditorStyle.Title(def, selectedPlacement)} [{selectedPlacement.x}, {selectedPlacement.y}]";
                    icon = HotspotEditorStyle.Icon(def);
                    metaLine = $"Kind: {def.Kind}";
                }
                else
                {
                    subtitle = $"Placement [{selectedPlacement.x}, {selectedPlacement.y}]";
                    icon = StudioBrand.Icon("Setup");
                    metaLine = "Missing definition";
                }
            }
            else if (currentHotspot != null)
            {
                headerTitle = "HOTSPOT INSPECTOR";
                subtitle = currentHotspot.displayName;
                icon = HotspotEditorStyle.Icon(currentHotspot);
                metaLine = $"Kind: {currentHotspot.Kind}";
            }
            else
            {
                headerTitle = "LEVEL INSPECTOR";
                subtitle = currentLevel.displayName;
                icon = StudioBrand.Icon(nameof(LevelDefinition));
                metaLine = $"{currentLevel.columns} × {currentLevel.rows} tiles  ·  {currentLevel.placements.Count} hotspots";
            }

            // Header toolbar
            var bar = new VisualElement();
            bar.AddToClassList("ttgs-inspector-bar");
            if (icon != null)
            {
                var barIcon = new Image { image = icon, scaleMode = ScaleMode.ScaleToFit };
                barIcon.AddToClassList("ttgs-inspector-bar-icon");
                bar.Add(barIcon);
            }
            bar.Add(StudioBrand.Label(headerTitle, "ttgs-inspector-bar-title", StudioBrand.Mono));

            if (hasPlacement || currentHotspot != null)
            {
                var levelBtn = StudioBrand.Button("Level", () =>
                {
                    session.Select(null);
                    selectedPlacement = null;
                    currentHotspot = null;
                    RebuildLevelInspector();
                }, false, "Deselect to show Level Settings");
                levelBtn.AddToClassList("ttgs-button-compact");
                bar.Add(levelBtn);
            }
            inspectorPane.Add(bar);

            // Banner card
            var banner = new VisualElement();
            banner.AddToClassList("ttgs-inspector-banner");
            if (icon != null)
            {
                var bIcon = new Image { image = icon, scaleMode = ScaleMode.ScaleToFit };
                bIcon.AddToClassList("ttgs-inspector-banner-icon");
                banner.Add(bIcon);
            }
            var bCopy = new VisualElement();
            bCopy.Add(StudioBrand.Label(subtitle ?? headerTitle, "ttgs-inspector-banner-title", StudioBrand.Heading));
            bCopy.Add(StudioBrand.Label(metaLine, "ttgs-inspector-banner-sub", StudioBrand.Mono));
            banner.Add(bCopy);
            inspectorPane.Add(banner);

            var scroll = new ScrollView();
            scroll.AddToClassList("ttgs-inspector-scroll");

            if (hasPlacement)
            {
                BuildPlacementInspectorFields(scroll, currentLevel, selectedPlacement);

                HotspotDefinition def = currentHotspot != null ? currentHotspot : session.Definition(selectedPlacement);
                if (def != null)
                {
                    var divider = new VisualElement();
                    divider.AddToClassList("ttgs-inspector-divider");
                    scroll.Add(divider);
                    scroll.Add(StudioBrand.Label("HOTSPOT DEFINITION", "ttgs-inspector-section-label", StudioBrand.Mono));
                    scroll.Add(new InspectorElement(def));
                }
            }
            else
            {
                UnityEngine.Object target = currentHotspot != null ? (UnityEngine.Object)currentHotspot : currentLevel;
                scroll.Add(new InspectorElement(target));
            }

            inspectorPane.Add(scroll);
        }

        private void BuildPlacementInspectorFields(VisualElement container, LevelDefinition level, HotspotPlacement placement)
        {
            var def = database != null ? database.FindHotspot(placement.definitionId) : null;

            var defField = new TextField("Definition") { value = def != null ? def.displayName : "Missing Definition", isReadOnly = true };
            container.Add(defField);

            var xField = new IntegerField("Column (X)") { value = placement.x, isDelayed = true };
            xField.RegisterValueChangedCallback(evt =>
            {
                MovePlacement(level, placement, evt.newValue, placement.y);
                xField.SetValueWithoutNotify(placement.x);
            });
            container.Add(xField);

            var yField = new IntegerField("Row (Y)") { value = placement.y, isDelayed = true };
            yField.RegisterValueChangedCallback(evt =>
            {
                MovePlacement(level, placement, placement.x, evt.newValue);
                yField.SetValueWithoutNotify(placement.y);
            });
            container.Add(yField);

            var rotSlider = new SliderInt("Rotation (90°)", 0, 3) { value = placement.rotationQuarterTurns, showInputField = true };
            rotSlider.RegisterValueChangedCallback(evt =>
            {
                EditPlacement(level, () => placement.rotationQuarterTurns = evt.newValue);
            });
            container.Add(rotSlider);

            var enabledToggle = new Toggle("Enabled") { value = placement.enabled };
            enabledToggle.RegisterValueChangedCallback(evt =>
            {
                EditPlacement(level, () => placement.enabled = evt.newValue);
            });
            container.Add(enabledToggle);

            var labelField = new TextField("Override Label") { value = placement.overrideLabel ?? "", isDelayed = true };
            labelField.RegisterValueChangedCallback(evt =>
            {
                EditPlacement(level, () => placement.overrideLabel = evt.newValue);
            });
            container.Add(labelField);

            var actions = new VisualElement();
            actions.AddToClassList("ttgs-placement-actions");
            if (def != null)
            {
                actions.Add(StudioBrand.Button("Edit Hotspot Asset", () =>
                {
                    selectedPlacement = null;
                    currentHotspot = def;
                    SelectAsset(def);
                }));
            }
            var delBtn = StudioBrand.Button("Delete Placement", () =>
            {
                session.Remove(placement.x, placement.y);
                selectedPlacement = null;
                RebuildLevelInspector();
            });
            delBtn.AddToClassList("ttgs-danger");
            actions.Add(delBtn);
            container.Add(actions);
        }

        private void MovePlacement(LevelDefinition level, HotspotPlacement placement, int x, int y)
        {
            x = Mathf.Clamp(x, 0, Mathf.Max(0, level.columns - 1));
            y = Mathf.Clamp(y, 0, Mathf.Max(0, level.rows - 1));
            if (level.placements.Any(p => p != placement && p.x == x && p.y == y)) return;
            EditPlacement(level, () => { placement.x = x; placement.y = y; });
        }

        private void EditPlacement(LevelDefinition level, Action change)
        {
            Undo.RecordObject(level, "Edit Placement");
            change();
            EditorUtility.SetDirty(level);
            session.Refresh();
            RebuildLevelInspector();
        }

        #endregion

        #region CRUD & Validation

        private void DuplicateSelected()
        {
            if (selectedNode?.Asset is LevelDefinition lvl) DuplicateLevel(lvl);
            else if (selectedNode?.Asset is ItemDefinition item) AddItem(GameAssetUtility.Duplicate(item));
            else if (selectedNode?.Asset is HotspotDefinition hotspot) DuplicateHotspot(hotspot);
        }

        private void DeleteSelected()
        {
            if (selectedNode?.Asset is LevelDefinition lvl) DeleteLevel(lvl);
            else if (selectedNode?.Asset is ItemDefinition item) DeleteItem(item);
            else if (selectedNode?.Asset is HotspotDefinition hotspot) DeleteHotspot(hotspot);
        }

        private void AddItem(ItemDefinition item)
        {
            Undo.RecordObject(database, "Add Item");
            database.items.Add(item);
            EditorUtility.SetDirty(database);
            SelectAsset(item);
        }

        private void DeleteItem(ItemDefinition item)
        {
            if (!EditorUtility.DisplayDialog("Delete Item", "Delete the item and clear its pickup and lock references?", "Delete", "Cancel"))
                return;
            Undo.RecordObject(database, "Remove Item");
            foreach (var pickup in database.pickables.Where(p => p != null && p.item == item))
            {
                Undo.RecordObject(pickup, "Clear Pickup Item");
                pickup.item = null;
                EditorUtility.SetDirty(pickup);
            }
            foreach (var interactable in database.interactables.Where(i => i != null && i.requiredKey == item))
            {
                Undo.RecordObject(interactable, "Clear Required Key");
                interactable.requiredKey = null;
                EditorUtility.SetDirty(interactable);
            }
            database.items.Remove(item);
            EditorUtility.SetDirty(database);
            GameAssetUtility.Delete(item);
            RebuildTree(preserveSelection: false);
        }

        private void CreateLevel()
        {
            if (database == null) return;
            var level = GameAssetUtility.Create<LevelDefinition>("Level " + (database.levels.Count + 1).ToString("00"));
            level.displayName = level.name;
            Undo.RecordObject(database, "Add Level");
            database.levels.Add(level);
            EditorUtility.SetDirty(database);
            SelectAsset(level);
        }

        private void DuplicateLevel(LevelDefinition level)
        {
            var copy = GameAssetUtility.Duplicate(level);
            Undo.RecordObject(database, "Duplicate Level");
            database.levels.Add(copy);
            EditorUtility.SetDirty(database);
            SelectAsset(copy);
        }

        private void DeleteLevel(LevelDefinition level)
        {
            if (!EditorUtility.DisplayDialog("Delete Level", "Delete '" + level.displayName + "' and its asset?", "Delete", "Cancel")) return;
            Undo.RecordObject(database, "Remove Level");
            database.levels.Remove(level);
            EditorUtility.SetDirty(database);
            if (currentLevel == level)
            {
                currentLevel = null;
                session.Bind(database, null);
                sceneView?.Clear();
            }
            GameAssetUtility.Delete(level);
            RebuildTree(preserveSelection: false);
        }

        private void ShowCreateHotspotMenu()
        {
            var menu = new GenericMenu();
            foreach (HotspotKind kind in Enum.GetValues(typeof(HotspotKind)))
            {
                var captured = kind;
                menu.AddItem(new GUIContent(kind.ToString()), false, () => CreateHotspot(captured));
            }
            menu.ShowAsContext();
        }

        private void CreateHotspot(HotspotKind kind)
        {
            var definition = GameAssetUtility.Create(kind);
            GameAssetUtility.Add(database, definition);
            SelectAsset(definition);
        }

        private void DuplicateHotspot(HotspotDefinition definition)
        {
            var copy = GameAssetUtility.Duplicate(definition);
            GameAssetUtility.Add(database, copy);
            SelectAsset(copy);
        }

        private void DeleteHotspot(HotspotDefinition definition)
        {
            if (!EditorUtility.DisplayDialog("Delete Hotspot", "Delete this asset and remove all of its level placements?", "Delete", "Cancel")) return;
            foreach (var level in database.levels.Where(v => v != null))
            {
                Undo.RecordObject(level, "Remove Hotspot Placements");
                level.placements.RemoveAll(p => p.definitionId == definition.Id);
                EditorUtility.SetDirty(level);
            }
            GameAssetUtility.Remove(database, definition);
            if (currentHotspot == definition) currentHotspot = null;
            GameAssetUtility.Delete(definition);
            RebuildTree(preserveSelection: false);
        }

        private void CreateMapMarkerProfile()
        {
            string path = EditorUtility.SaveFilePanelInProject("Create Map Marker Profile", "PrototypeMapMarkers", "asset", "Choose where to save the marker profile.");
            if (string.IsNullOrEmpty(path)) return;
            var style = CreateInstance<PrototypeMapMarkersSO>();
            AssetDatabase.CreateAsset(style, path);
            SelectAsset(style);
        }

        private void Export()
        {
            if (database == null) return;
            var path = EditorUtility.SaveFilePanel("Export Game JSON", Application.dataPath, "game-data", "json");
            if (string.IsNullOrEmpty(path)) return;
            try { GameJson.Export(database, path); Debug.Log("Exported " + path); }
            catch (Exception exception) { Debug.LogException(exception); EditorUtility.DisplayDialog("Export failed", exception.Message, "OK"); }
        }

        private void Import()
        {
            if (database == null) return;
            var path = EditorUtility.OpenFilePanel("Import Game JSON", Application.dataPath, "json");
            if (string.IsNullOrEmpty(path)) return;
            if (!EditorUtility.DisplayDialog("Import JSON", "Merge records by ID? Back up the project before importing.", "Import", "Cancel")) return;
            try { GameJson.Import(database, path); session.Refresh(); RebuildTree(preserveSelection: true); }
            catch (Exception exception) { Debug.LogException(exception); EditorUtility.DisplayDialog("Import failed", exception.Message, "OK"); }
        }

        private void RunDatabaseIntegrityCheck()
        {
            if (database == null) return;
            var issues = new List<string>();
            var ids = new HashSet<string>();
            var keys = new HashSet<ItemDefinition>(database.items.Where(item => item != null && item.kind == ItemKind.Key));
            var catalog = new HashSet<ItemDefinition>(database.items);
            var playersByLevel = new Dictionary<LevelDefinition, PlayerDefinition>();

            foreach (var definition in database.levels.Cast<IdentifiedAsset>().Concat(database.AllHotspots()).Concat(database.items))
            {
                if (definition == null)
                    issues.Add("The database has an empty asset slot.");
                else if (string.IsNullOrEmpty(definition.Id) || !ids.Add(definition.Id))
                    issues.Add($"Missing or duplicate ID on '{definition.name}'.");
            }

            for (int i = 0; i < database.levels.Count; i++)
            {
                LevelDefinition lvl = database.levels[i];
                if (lvl == null) { issues.Add($"Level slot [{i}] is null."); continue; }
                if (lvl.columns < 1 || lvl.rows < 1 || !(lvl.cellSize > 0f) || float.IsInfinity(lvl.cellSize))
                    issues.Add($"{lvl.displayName}: invalid grid dimensions.");
                var placementIds = new HashSet<string>();
                var cells = new HashSet<Vector2Int>();

                int playerCount = 0;
                for (int j = 0; j < lvl.placements.Count; j++)
                {
                    HotspotPlacement p = lvl.placements[j];
                    if (p == null) { issues.Add($"{lvl.displayName}: null placement."); continue; }
                    if (string.IsNullOrEmpty(p.id) || !placementIds.Add(p.id) || !cells.Add(new Vector2Int(p.x, p.y)))
                        issues.Add($"{lvl.displayName}: missing ID or duplicate placement at [{p.x},{p.y}].");
                    if (p.x < 0 || p.y < 0 || p.x >= lvl.columns || p.y >= lvl.rows)
                        issues.Add($"{lvl.displayName}: placement [{p.x},{p.y}] is out of grid bounds.");
                    HotspotDefinition def = database.FindHotspot(p.definitionId);
                    if (def == null)
                        issues.Add($"{lvl.displayName}: placement [{p.x},{p.y}] references missing ID '{p.definitionId}'.");
                    else if (def is PlayerDefinition player && p.enabled && player.spawnAtRuntime)
                    {
                        playerCount++;
                        playersByLevel[lvl] = player;
                    }
                }

                if (playerCount == 0) issues.Add($"{lvl.displayName}: no Player placement.");
                else if (playerCount > 1) issues.Add($"{lvl.displayName}: {playerCount} Player placements found (expected 1).");
            }

            foreach (var h in database.AllHotspots())
            {
                if (h == null) continue;
                if (h is PickableDefinition pickup && pickup.item != null && !catalog.Contains(pickup.item))
                    issues.Add($"Pickup '{h.displayName}' references an item outside the catalog.");
                if (h is InteractableDefinition interactable && interactable.requiredKey != null && !keys.Contains(interactable.requiredKey))
                    issues.Add($"Interactable '{h.displayName}' requires a key from this database's catalog.");
                if (h is TriggerDefinition trigger && !string.IsNullOrEmpty(trigger.nextLevelId) && database.FindLevel(trigger.nextLevelId) == null)
                    issues.Add($"Trigger '{h.displayName}' references a missing level.");
                if (h.spawnAtRuntime && h.prefab == null)
                    issues.Add($"Hotspot '{h.displayName}' ({h.Kind}) has no prefab assigned (will use runtime fallback).");
            }

            foreach (var entry in playersByLevel)
            {
                foreach (var placement in entry.Key.placements)
                {
                    if (placement == null || !placement.enabled ||
                        database.FindHotspot(placement.definitionId) is not TriggerDefinition trigger ||
                        !trigger.spawnAtRuntime || trigger.action != TriggerAction.EndLevel) continue;
                    var destination = string.IsNullOrEmpty(trigger.nextLevelId)
                        ? database.levels[(database.levels.IndexOf(entry.Key) + 1) % database.levels.Count]
                        : database.FindLevel(trigger.nextLevelId);
                    if (destination != null && playersByLevel.TryGetValue(destination, out PlayerDefinition player) && player != entry.Value)
                        issues.Add($"{entry.Key.displayName} → {destination.displayName}: streaming requires the same player definition.");
                }
            }

            if (issues.Count == 0)
            {
                EditorUtility.DisplayDialog("Database Check", "All checks passed with 0 issues!", "OK");
            }
            else
            {
                string summary = string.Join("\n• ", issues.Take(15));
                if (issues.Count > 15) summary += $"\n... and {issues.Count - 15} more (see Console).";
                Debug.LogWarning("[TappyTale DB Check]\n• " + string.Join("\n• ", issues), database);
                EditorUtility.DisplayDialog("Database Check (" + issues.Count + " issues)", "• " + summary, "OK");
            }
        }

        private static string ShortName(string text, int length) =>
            string.IsNullOrEmpty(text) ? "Unnamed" :
            text.Length <= length ? text : text.Substring(0, length - 1) + "…";

        #endregion
    }
}
#endif
