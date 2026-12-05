using System;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Feedback/Map Marker Profile")]
    public sealed class PrototypeMapMarkersSO : ScriptableObject
    {
        public enum Shape { Ring, Diamond, Hexagon, Square }

        [Serializable]
        public sealed class Marker
        {
            public bool visible = true;
            public Shape shape;
            [ColorUsage(true, true)] public Color color = Color.white;
            [Range(0.05f, 0.7f)] public float cellRadius = 0.34f;
            [Tooltip("Optional VFX prefab centered on the grid tile. The outline is used when this field is empty.")]
            public GameObject prefab;
        }

        [Tooltip("Shared transparent material for the ground outlines. It must support vertex color.")]
        public Material outlineMaterial;
        [Min(0.001f)] public float height = 0.025f;
        [Min(0.005f)] public float lineWidth = 0.055f;
        [Min(0f)] public float pulseSpeed = 1.1f;
        public Marker pickup = new Marker { color = new Color(1f, 0.75f, 0.24f), cellRadius = 0.27f };
        public Marker interactable = new Marker { color = new Color(0.36f, 0.94f, 1f), shape = Shape.Square };
        public Marker exit = new Marker { color = new Color(0.78f, 0.51f, 1f), shape = Shape.Diamond, cellRadius = 0.46f };
        public Marker boss = new Marker { color = new Color(1f, 0.32f, 0.45f), shape = Shape.Hexagon, cellRadius = 0.45f };

        public Marker For(HotspotDefinition definition) => definition switch
        {
            TriggerDefinition trigger when trigger.action == TriggerAction.EndLevel => exit,
            PickableDefinition => pickup,
            InteractableDefinition => interactable,
            BossDefinition => boss,
            _ => null
        };
    }
}
