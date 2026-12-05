using System.Collections.Generic;
using TappyTale.Runtime;
using UnityEngine;

namespace TappyTale.Streamer
{
    /// <summary>
    /// Runtime bridge for a StreamerGraph. Game systems can call TriggerEvent("levelExit")
    /// or TriggerEvent("playerIsDead", true) without knowing about scene routing.
    /// </summary>
    public sealed class StreamerRuntime : MonoBehaviour
    {
        [SerializeField] private StreamerGraph graph;
        [SerializeField] private bool loadStartSceneOnAwake;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private SceneFlowSettings sceneFlow = new SceneFlowSettings();

        public StreamerGraph Graph => graph;

        private void Awake()
        {
            if (loadStartSceneOnAwake) LoadStartScene();
        }

        public void LoadStartScene()
        {
            if (graph == null || string.IsNullOrEmpty(graph.startScenePath)) return;
            LoadScenePath(graph.startScenePath);
        }

        public void TriggerEvent(string eventName)
        {
            TriggerEvent(eventName, true);
        }

        public void TriggerEvent(string eventName, bool value)
        {
            if (graph == null || string.IsNullOrEmpty(eventName)) return;

            List<StreamerNodeData> events = graph.nodes.FindAll(node =>
                node != null && node.kind == StreamerNodeKind.Event && node.eventName == eventName && node.eventValue == value);

            foreach (StreamerNodeData eventNode in events)
            {
                foreach (StreamerNodeData target in graph.GetTargets(eventNode.id))
                {
                    if (target.kind == StreamerNodeKind.Level)
                    {
                        if (gameManager == null)
                            Debug.LogWarning("Assign a GameManager to route Streamer events to levels.", this);
                        else if (graph.database != null && gameManager.Database != graph.database)
                            Debug.LogWarning("Streamer and GameManager must use the same database for Level routes.", this);
                        else
                            gameManager.TransitionToLevel(target.levelId);
                    }
                    else if (target.kind == StreamerNodeKind.Scene && !string.IsNullOrEmpty(target.scenePath))
                        LoadScenePath(target.scenePath);
                    else if (target.kind == StreamerNodeKind.Start && !string.IsNullOrEmpty(graph.startScenePath))
                        LoadScenePath(graph.startScenePath);
                }
            }
        }

        private void LoadScenePath(string scenePath)
        {
            SceneFlow.TryLoad(scenePath, sceneFlow);
        }
    }
}
