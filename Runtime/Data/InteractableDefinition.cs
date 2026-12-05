using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/InteractableDefinition.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Interactable")]
    public sealed class InteractableDefinition : HotspotDefinition
    {
        public override HotspotKind Kind => HotspotKind.Interactable;
        public InteractableAction action;
        public ItemDefinition requiredKey;
        public string requiredKeyId;
        public string RequiredKeyId => requiredKey != null ? requiredKey.Id : requiredKeyId;
        public string eventKey;
        public bool oneShot = true;
    }
}
