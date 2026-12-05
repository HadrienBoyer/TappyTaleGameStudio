using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/IntVariable.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Signals/Int Variable")]
    public sealed class IntVariable : ScriptableObject
    {
        [SerializeField] private int initialValue;
        [NonSerialized] private int runtimeValue;
        [NonSerialized] private bool initialized;
        public event Action<int> Changed;
        public int Value => initialized ? runtimeValue : initialValue;
        public void Set(int value) { initialized = true; runtimeValue = value; Changed?.Invoke(value); }
        public void ResetRuntime() { initialized = true; runtimeValue = initialValue; Changed?.Invoke(runtimeValue); }
        private void OnEnable() { initialized = false; }
    }
}
