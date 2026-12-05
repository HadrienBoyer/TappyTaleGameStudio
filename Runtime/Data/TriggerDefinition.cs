using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/TriggerDefinition.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Trigger")]
    public sealed class TriggerDefinition : HotspotDefinition
    {
        public override HotspotKind Kind => HotspotKind.Trigger;
        public TriggerAction action;
        [TextArea(2, 8)] public string dialogue;
        public string eventKey;
        public string nextLevelId;
        public AudioClip audioClip;
        public bool oneShot = true;
        public float delaySeconds;
    }
}
