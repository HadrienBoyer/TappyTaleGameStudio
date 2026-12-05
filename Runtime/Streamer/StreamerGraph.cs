using System;
using System.Collections.Generic;
using TappyTale.GameEditor.Data;
using UnityEngine;

namespace TappyTale.Streamer
{
    public enum StreamerNodeKind
    {
        Start,
        Event,
        Scene,
        Level
    }

    [Serializable]
    public sealed class StreamerNodeData
    {
        public string id = Guid.NewGuid().ToString("N");
        public StreamerNodeKind kind;
        public string title;
        public string eventName;
        public bool eventValue = true;
        public string scenePath;
        public string levelId;
        public Vector2 position;
    }

    [Serializable]
    public sealed class StreamerConnectionData
    {
        public string outputNodeId;
        public string inputNodeId;
    }

    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/StreamerGraph.png")]
    [CreateAssetMenu(fileName = "StreamerGraph", menuName = "Tappy Tale/Streamer Graph")]
    public sealed class StreamerGraph : ScriptableObject
    {
        [Tooltip("Scene loaded by the Start node when the graph begins.")]
        public string startScenePath;
        public GameDatabase database;

        public List<StreamerNodeData> nodes = new List<StreamerNodeData>();
        public List<StreamerConnectionData> connections = new List<StreamerConnectionData>();

        public StreamerNodeData FindNode(string id)
        {
            return nodes.Find(node => node != null && node.id == id);
        }

        public IEnumerable<StreamerNodeData> GetTargets(string outputNodeId)
        {
            foreach (StreamerConnectionData connection in connections)
            {
                if (connection != null && connection.outputNodeId == outputNodeId)
                {
                    StreamerNodeData target = FindNode(connection.inputNodeId);
                    if (target != null) yield return target;
                }
            }
        }

        public static StreamerGraph CreateDefault()
        {
            StreamerGraph graph = CreateInstance<StreamerGraph>();
            graph.nodes.Add(new StreamerNodeData
            {
                kind = StreamerNodeKind.Start,
                title = "Main Menu",
                position = new Vector2(80f, 160f)
            });
            return graph;
        }
    }
}
