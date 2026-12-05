using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/PlayerDefinition.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Player Data")]
    public sealed class PlayerData : ScriptableObject
    {
        // The variables hold per-run values and notify listeners when gameplay changes them.
        public IntVariable health;
        public IntVariable coins;
        public StringSetVariable keys;
    }
}
