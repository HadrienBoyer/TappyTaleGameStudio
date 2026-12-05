using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    public abstract class HotspotDefinition : IdentifiedAsset
    {
        public string displayName = "New Hotspot";
        [TextArea(2, 5)] public string description;
        public Color editorColor = Color.white;
        public Texture2D icon;
        public GameObject prefab;
        public Vector3 worldOffset;
        public bool spawnAtRuntime = true;
        public abstract HotspotKind Kind { get; }
    }
}
