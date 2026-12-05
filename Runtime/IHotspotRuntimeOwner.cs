using TappyTale.GameEditor.Data;
using UnityEngine;

namespace TappyTale.Runtime
{
    public interface IHotspotRuntimeOwner
    {
        bool TryActivateHotspot(HotspotRuntimeBinding binding);
        void NotifyHotspotDefeated(HotspotRuntimeBinding binding);
    }
}
