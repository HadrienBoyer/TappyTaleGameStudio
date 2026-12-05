using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Serializable]
    public sealed class HotspotPlacement
    {
        public string id = Guid.NewGuid().ToString("N");
        public string definitionId;
        public int x;
        public int y;
        public int rotationQuarterTurns;
        public bool enabled = true;
        public string overrideLabel = "";
    }
}
