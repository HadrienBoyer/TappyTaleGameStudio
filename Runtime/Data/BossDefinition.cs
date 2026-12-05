using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/BossDefinition.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Boss")]
    public sealed class BossDefinition : HotspotDefinition
    {
        public override HotspotKind Kind => HotspotKind.Boss;
        public int maxHealth = 25;
        public int contactDamage = 2;
        public float moveSpeed = 1.5f;
        public int rewardCoins = 10;
        public string phaseDescription;
    }
}
