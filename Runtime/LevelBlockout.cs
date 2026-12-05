using TappyTale.GameEditor.Data;
using UnityEngine;

namespace TappyTale.Runtime
{
    /// <summary>Editor-only visual snapshot. The generator tags its root EditorOnly for build exclusion.</summary>
    [DisallowMultipleComponent]
    public sealed class LevelBlockout : MonoBehaviour
    {
        public GameDatabase database;
        public LevelDefinition level;
        [HideInInspector] public GameObject generatedContent;
        [HideInInspector] public bool restoreAfterPlay;
        private void OnEnable()
        {
            if (Application.isPlaying) gameObject.SetActive(false);
        }
    }
}
