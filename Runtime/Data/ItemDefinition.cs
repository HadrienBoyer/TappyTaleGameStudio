using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    public enum ItemKind
    {
        Health,
        Currency,
        Key,
        Custom
    }

    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/ItemDefinition.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Studio/Item")]
    public sealed class ItemDefinition : IdentifiedAsset
    {
        public string displayName = "New Item";
        [TextArea] public string description;
        public ItemKind kind;
    }
}
