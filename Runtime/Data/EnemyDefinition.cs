using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/EnemyDefinition.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Enemy")]
    public sealed class EnemyDefinition : HotspotDefinition
    {
        public override HotspotKind Kind => HotspotKind.Enemy;
        public int maxHealth = 3;
        public int contactDamage = 1;
        public float moveSpeed = 2f;
        public int rewardCoins = 1;
    }
}
