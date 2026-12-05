using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/PrototypeFeedbackPaletteSO.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Feedback/Prototype Feedback Palette")]
    public sealed class PrototypeFeedbackPaletteSO : ScriptableObject
    {
        [Header("Level & Spawning")]
        public FeedbackCueSO onLevelLoaded;
        public FeedbackCueSO onHotspotSpawn;

        [Header("Pickables")]
        public FeedbackCueSO onPickupCoin;
        public FeedbackCueSO onPickupKey;
        public FeedbackCueSO onPickupHealth;

        [Header("Interactables")]
        public FeedbackCueSO onInteractSuccess;
        public FeedbackCueSO onInteractLocked;

        [Header("Triggers & Dialogue")]
        public FeedbackCueSO onTriggerActivated;
        public FeedbackCueSO onDialogueBlip;

        [Header("Map Markers")]
        public PrototypeMapMarkersSO mapMarkers;

        [Header("Toasts")]
        public FeedbackCueSO onLevelToast;
        public FeedbackCueSO onVictoryToast;
        public FeedbackCueSO onDefeatToast;

        [Header("Combat & Movement (Bleak Sword Feel)")]
        public FeedbackCueSO onPlayerDash;
        public FeedbackCueSO onPlayerAttack;
        public FeedbackCueSO onEnemyHit;
        public FeedbackCueSO onEnemyDefeated;
    }
}
