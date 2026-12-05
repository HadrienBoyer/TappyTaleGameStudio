using System;
using System.Collections.Generic;
using System.Linq;
using TappyTale.EditorStudio;
using TappyTale.GameEditor.Data;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace TappyTale.Streamer.Editor
{
    public sealed class StreamerGraphWindow : EditorWindow
    {
        [SerializeField] private StreamerGraph graph;
        private StreamerGraphView graphView;
        private Label graphLabel;
        private ToolbarMenu startSceneMenu;
        private ObjectField databaseField;

        [MenuItem("Tools/Tappy Tale/Streamer/Open Graph", false, 300)]
        private static void Open()
        {
            GetWindow<StreamerGraphWindow>("Streamer").Show();
        }

        [MenuItem("Tools/Tappy Tale/Streamer/New Graph", false, 301)]
        private static void CreateGraph()
        {
            string path = EditorUtility.SaveFilePanelInProject("Create Streamer Graph", "StreamerGraph", "asset", "Choose a location for the graph.");
            if (string.IsNullOrEmpty(path)) return;

            StreamerGraph asset = StreamerGraph.CreateDefault();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            OpenGraph(asset);
        }

        public static void OpenGraph(StreamerGraph asset)
        {
            StreamerGraphWindow window = GetWindow<StreamerGraphWindow>("Streamer");
            window.SaveGraph();
            window.graph = asset;
            window.BuildGraph();
            window.Show();
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            graphView = null;
            titleContent = new GUIContent("Streamer", StudioBrand.Mark);
            StudioBrand.Apply(rootVisualElement);
            rootVisualElement.AddToClassList("streamer-window");
            StyleSheet styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                System.IO.Path.ChangeExtension(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this)), ".uss"));
            if (styleSheet != null && !rootVisualElement.styleSheets.Contains(styleSheet)) rootVisualElement.styleSheets.Add(styleSheet);
            rootVisualElement.Add(StudioBrand.Header("Streamer", "TAPPY TALE GAME STUDIO  /  03 ROUTE"));

            var toolbar = new VisualElement();
            toolbar.AddToClassList("ttgs-row");
            toolbar.AddToClassList("streamer-toolbar");
            toolbar.Add(StudioBrand.Button("Open Graph", OpenAsset));
            toolbar.Add(StudioBrand.Button("New Graph", CreateGraph, true));
            toolbar.Add(StudioBrand.Button("+ Event", () => AddNode(StreamerNodeKind.Event)));
            toolbar.Add(StudioBrand.Button("+ Scene", () => AddNode(StreamerNodeKind.Scene)));
            toolbar.Add(StudioBrand.Button("+ Level", () => AddNode(StreamerNodeKind.Level)));
            toolbar.Add(StudioBrand.Button("Start", StartWindow.Open));
            databaseField = new ObjectField("Database") { objectType = typeof(GameDatabase), allowSceneObjects = false };
            databaseField.RegisterValueChangedCallback(change =>
            {
                if (graph == null) return;
                SaveGraph();
                EditGraph("Set Streamer database", () => graph.database = change.newValue as GameDatabase);
                BuildGraph();
            });
            toolbar.Add(databaseField);
            startSceneMenu = new ToolbarMenu { text = "Start scene: Select a graph" };
            toolbar.Add(startSceneMenu);
            rootVisualElement.Add(toolbar);

            graphLabel = StudioBrand.Label("", "graph-label", StudioBrand.Mono);
            rootVisualElement.Add(graphLabel);

            BuildGraph();
        }

        private void OpenAsset()
        {
            string path = EditorUtility.OpenFilePanel("Open Streamer Graph", Application.dataPath, "asset");
            if (string.IsNullOrEmpty(path)) return;
            if (path.StartsWith(Application.dataPath, StringComparison.Ordinal))
                OpenGraph(AssetDatabase.LoadAssetAtPath<StreamerGraph>("Assets" + path.Substring(Application.dataPath.Length)));
        }

        private void BuildGraph()
        {
            if (graphView == null)
            {
                graphView = new StreamerGraphView(this);
                rootVisualElement.Add(graphView);
            }

            graphView.Load(graph);
            if (databaseField != null)
            {
                databaseField.SetEnabled(graph != null);
                databaseField.SetValueWithoutNotify(graph != null ? graph.database : null);
            }
            if (graphLabel != null) graphLabel.text = graph == null ? "Create or open a Streamer Graph asset." : graph.name + "  ·  drag from event outputs to scene or level inputs";
            RefreshStartSceneMenu();
        }

        private void RefreshStartSceneMenu()
        {
            if (startSceneMenu == null) return;
            startSceneMenu.menu.ClearItems();
            startSceneMenu.text = string.IsNullOrEmpty(graph?.startScenePath) ? "Start scene: None" : "Start scene: " + graph.startScenePath;
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes.Where(item => item.enabled))
            {
                string scenePath = scene.path;
                startSceneMenu.menu.AppendAction(scenePath, _ => SetStartScene(scenePath), DropdownMenuAction.AlwaysEnabled);
            }
        }

        private void SetStartScene(string scenePath)
        {
            if (graph == null) return;
            SaveGraph();
            Undo.RecordObject(graph, "Set Streamer start scene");
            graph.startScenePath = scenePath;
            EditorUtility.SetDirty(graph);
            BuildGraph();
        }

        private void AddNode(StreamerNodeKind kind)
        {
            if (graph == null)
            {
                EditorUtility.DisplayDialog("Streamer", "Create or open a Streamer Graph first.", "OK");
                return;
            }

            SaveGraph();
            Undo.RecordObject(graph, "Add Streamer node");
            graph.nodes.Add(new StreamerNodeData
            {
                kind = kind,
                title = "New " + kind,
                eventName = kind == StreamerNodeKind.Event ? "levelExit" : string.Empty,
                position = new Vector2(320f + graph.nodes.Count * 24f, 160f + graph.nodes.Count * 20f)
            });
            EditorUtility.SetDirty(graph);
            BuildGraph();
        }

        private void SaveGraph()
        {
            if (graph == null || graphView == null) return;
            graphView.Save(graph);
            EditorUtility.SetDirty(graph);
            AssetDatabase.SaveAssets();
        }

        internal StreamerGraph Graph => graph;

        internal void EditGraph(string title, Action edit)
        {
            if (graph == null) return;
            Undo.RecordObject(graph, title);
            edit();
            EditorUtility.SetDirty(graph);
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += BuildGraph;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= BuildGraph;
            SaveGraph();
        }

    }

    internal sealed class StreamerGraphView : GraphView
    {
        private readonly StreamerGraphWindow owner;
        private readonly Dictionary<string, StreamerNodeView> views = new Dictionary<string, StreamerNodeView>();

        public StreamerGraphView(StreamerGraphWindow owner)
        {
            this.owner = owner;
            style.flexGrow = 1;
            Insert(0, new GridBackground());
            SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);
            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());
            graphViewChanged = OnGraphChanged;
        }

        public void Load(StreamerGraph graph)
        {
            graphViewChanged = null;
            DeleteElements(graphElements.Where(element => element is Node || element is Edge).ToList());
            graphViewChanged = OnGraphChanged;
            views.Clear();
            if (graph == null) return;

            foreach (StreamerNodeData data in graph.nodes.Where(node => node != null))
            {
                StreamerNodeView view = new StreamerNodeView(data, graph, owner);
                if (!views.TryAdd(data.id, view)) continue;
                AddElement(view);
            }

            foreach (StreamerConnectionData connection in graph.connections.Where(item => item != null))
            {
                if (!views.TryGetValue(connection.outputNodeId, out StreamerNodeView output) || !views.TryGetValue(connection.inputNodeId, out StreamerNodeView input)) continue;
                if (output.OutputPort == null || input.InputPort == null) continue;
                Edge edge = output.OutputPort.ConnectTo(input.InputPort);
                AddElement(edge);
            }
        }

        public void Save(StreamerGraph graph)
        {
            foreach (KeyValuePair<string, StreamerNodeView> item in views)
            {
                StreamerNodeData data = graph.FindNode(item.Key);
                if (data != null) data.position = item.Value.GetPosition().position;
            }

            graph.connections.Clear();
            foreach (Edge edge in edges)
            {
                StreamerNodeView output = edge.output?.node as StreamerNodeView;
                StreamerNodeView input = edge.input?.node as StreamerNodeView;
                if (output == null || input == null) continue;
                graph.connections.Add(new StreamerConnectionData
                {
                    outputNodeId = output.DataId,
                    inputNodeId = input.DataId
                });
            }
        }

        public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
        {
            return ports.Where(port => port.direction != startPort.direction && port.node != startPort.node).ToList();
        }

        private GraphViewChange OnGraphChanged(GraphViewChange change)
        {
            owner.EditGraph("Edit Streamer layout", () =>
            {
                StreamerGraph graph = owner.Graph;
                if (change.elementsToRemove != null)
                {
                    foreach (var element in change.elementsToRemove)
                    {
                        if (element is StreamerNodeView node)
                        {
                            views.Remove(node.DataId);
                            graph.nodes.RemoveAll(data => data != null && data.id == node.DataId);
                            graph.connections.RemoveAll(edge => edge != null &&
                                (edge.outputNodeId == node.DataId || edge.inputNodeId == node.DataId));
                        }
                        else if (element is Edge edge &&
                            edge.output?.node is StreamerNodeView output && edge.input?.node is StreamerNodeView input)
                        {
                            graph.connections.RemoveAll(connection => connection != null &&
                                connection.outputNodeId == output.DataId && connection.inputNodeId == input.DataId);
                        }
                    }
                }

                if (change.edgesToCreate != null)
                {
                    foreach (Edge edge in change.edgesToCreate)
                    {
                        if (edge.output?.node is StreamerNodeView output && edge.input?.node is StreamerNodeView input)
                            graph.connections.Add(new StreamerConnectionData { outputNodeId = output.DataId, inputNodeId = input.DataId });
                    }
                }

                if (change.movedElements != null)
                {
                    foreach (var element in change.movedElements)
                        if (element is StreamerNodeView node && graph.FindNode(node.DataId) is StreamerNodeData data)
                            data.position = node.GetPosition().position;
                }
            });
            return change;
        }
    }

    internal sealed class StreamerNodeView : Node
    {
        private readonly StreamerNodeData data;
        private readonly StreamerGraphWindow owner;
        private TextField eventField;
        private Toggle valueToggle;
        private PopupField<string> sceneField;

        public Port OutputPort { get; }
        public Port InputPort { get; }
        public string DataId => data.id;

        public StreamerNodeView(StreamerNodeData data, StreamerGraph graph, StreamerGraphWindow owner)
        {
            this.data = data;
            this.owner = owner;
            title = data.kind == StreamerNodeKind.Start
                ? "START · " + (string.IsNullOrEmpty(graph.startScenePath) ? "Select scene" : System.IO.Path.GetFileNameWithoutExtension(graph.startScenePath))
                : data.kind == StreamerNodeKind.Scene
                    ? "SCENE · " + (string.IsNullOrEmpty(data.scenePath) ? "Select scene" : System.IO.Path.GetFileNameWithoutExtension(data.scenePath))
                    : data.kind == StreamerNodeKind.Level ? "LEVEL" : "EVENT";
            viewDataKey = data.id;
            SetPosition(new Rect(data.position, new Vector2(240f, 160f)));

            if (data.kind == StreamerNodeKind.Start)
            {
                InputPort = InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Single, typeof(bool));
                inputContainer.Add(InputPort);
                extensionContainer.Add(new Label(string.IsNullOrEmpty(graph.startScenePath) ? "Choose a Start scene above" : graph.startScenePath));
            }
            else if (data.kind == StreamerNodeKind.Event)
            {
                eventField = new TextField("Event") { value = data.eventName };
                eventField.RegisterValueChangedCallback(change => owner.EditGraph("Set Streamer event", () => data.eventName = change.newValue));
                valueToggle = new Toggle(" == true") { value = data.eventValue };
                valueToggle.RegisterValueChangedCallback(change => owner.EditGraph("Set Streamer event value", () => data.eventValue = change.newValue));
                extensionContainer.Add(eventField);
                extensionContainer.Add(valueToggle);
                OutputPort = InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Multi, typeof(bool));
                OutputPort.portName = "then";
                outputContainer.Add(OutputPort);
            }
            else if (data.kind == StreamerNodeKind.Level)
            {
                var levels = graph.database != null
                    ? graph.database.levels.Where(level => level != null).ToList()
                    : new List<LevelDefinition>();
                var levelMenu = new ToolbarMenu { text = "Level: " + (graph.database != null
                    ? graph.database.FindLevel(data.levelId)?.displayName ?? "Select level"
                    : "Assign a database above") };
                foreach (var level in levels)
                    levelMenu.menu.AppendAction(level.displayName + " (" + level.Id + ")", _ =>
                    {
                        owner.EditGraph("Set Streamer level", () => data.levelId = level.Id);
                        levelMenu.text = "Level: " + level.displayName;
                    });
                extensionContainer.Add(levelMenu);
                InputPort = InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Multi, typeof(bool));
                InputPort.portName = "load";
                inputContainer.Add(InputPort);
            }
            else
            {
                List<string> scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToList();
                if (scenes.Count == 0) scenes.Add("No scenes in Build Settings");
                if (!scenes.Contains(data.scenePath)) scenes.Insert(0, string.IsNullOrEmpty(data.scenePath) ? "Select scene..." : data.scenePath);
                sceneField = new PopupField<string>("Scene", scenes, Mathf.Max(0, scenes.IndexOf(data.scenePath)));
                sceneField.RegisterValueChangedCallback(change => owner.EditGraph("Set Streamer scene", () => data.scenePath = change.newValue));
                extensionContainer.Add(sceneField);
                InputPort = InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Multi, typeof(bool));
                InputPort.portName = "load";
                inputContainer.Add(InputPort);
            }

            RefreshExpandedState();
            RefreshPorts();
        }
    }
}
