using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/PickableDefinition.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Pickable")]
    public sealed class PickableDefinition : HotspotDefinition
    {
        public override HotspotKind Kind => HotspotKind.Pickable;
        public ItemDefinition item;
        public PickableAction action;

        public PickableAction EffectiveAction => item == null ? action : item.kind switch
        {
            ItemKind.Health => PickableAction.Health,
            ItemKind.Currency => PickableAction.Coins,
            ItemKind.Key => PickableAction.Key,
            _ => PickableAction.Custom
        };

        public string ResolveItemKey(string fallback)
        {
            return item != null ? item.Id : string.IsNullOrEmpty(itemKey) ? fallback : itemKey;
        }

        public int amount = 1;
        public string itemKey;
    }
}
