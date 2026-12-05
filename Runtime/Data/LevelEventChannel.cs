using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/LevelEventChannel.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Signals/Level Event")]
    public sealed class LevelEventChannel : ScriptableObject
    {
        public event Action<string> Raised;
        public event Action<string, Transform> RaisedWithSource;

        public void Raise(string key) => Raise(key, null);

        public void Raise(string key, Transform source)
        {
            RaisedWithSource?.Invoke(key, source);
            Raised?.Invoke(key);
        }
    }
}
