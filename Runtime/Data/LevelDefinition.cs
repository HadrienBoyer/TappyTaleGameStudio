using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/LevelDefinition.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Level")]
    public sealed class LevelDefinition : IdentifiedAsset
    {
        public string displayName = "New Level";
        [TextArea(2, 6)] public string description;
        [Min(1)] public int columns = 10;
        [Min(1)] public int rows = 10;
        [Min(0.01f)] public float cellSize = 2f;
        public Vector3 origin;
        public List<HotspotPlacement> placements = new List<HotspotPlacement>();
        protected override void OnValidate()
        {
            base.OnValidate();
            columns = Mathf.Clamp(columns, 1, 128);
            rows = Mathf.Clamp(rows, 1, 128);
            cellSize = Mathf.Max(0.01f, cellSize);
        }
    }
}
