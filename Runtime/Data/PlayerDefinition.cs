using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/PlayerDefinition.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Player")]
    public sealed class PlayerDefinition : HotspotDefinition
    {
        public override HotspotKind Kind => HotspotKind.Player;
        public int maxHealth = 5;
        public float moveSpeed = 5f;
        public int attackDamage = 1;
    }
}
