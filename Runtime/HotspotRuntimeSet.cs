using TappyTale.GameEditor.Data;
using UnityEngine;

namespace TappyTale.Runtime
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/HotspotRuntimeSet.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Runtime Sets/Hotspot Runtime Set")]
    public sealed class HotspotRuntimeSet : RuntimeSet<HotspotRuntimeBinding>
    {
        public HotspotRuntimeBinding FindFirstOfKind(HotspotKind kind)
        {
            var list = Items;
            for (int i = 0; i < list.Count; i++)
            {
                HotspotRuntimeBinding item = list[i];
                if (item != null && item.Definition != null && item.Definition.Kind == kind)
                {
                    return item;
                }
            }
            return null;
        }

        public int CountByKind(HotspotKind kind)
        {
            int total = 0;
            var list = Items;
            for (int i = 0; i < list.Count; i++)
            {
                HotspotRuntimeBinding item = list[i];
                if (item != null && item.Definition != null && item.Definition.Kind == kind)
                {
                    total++;
                }
            }
            return total;
        }
    }
}
