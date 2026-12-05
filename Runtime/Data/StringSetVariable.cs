using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/StringSetVariable.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Signals/String Set Variable")]
    public sealed class StringSetVariable : ScriptableObject
    {
        [SerializeField] private List<string> initialValues = new List<string>();

        [NonSerialized] private readonly HashSet<string> runtimeValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        [NonSerialized] private bool initialized;

        public event Action<IReadOnlyCollection<string>> Changed;

        public IReadOnlyCollection<string> Values
        {
            get
            {
                EnsureInitialized();
                return runtimeValues;
            }
        }

        public int Count
        {
            get
            {
                EnsureInitialized();
                return runtimeValues.Count;
            }
        }

        public bool Contains(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            EnsureInitialized();
            return runtimeValues.Contains(value.Trim());
        }

        public bool Add(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            EnsureInitialized();
            if (runtimeValues.Add(value.Trim()))
            {
                Changed?.Invoke(runtimeValues);
                return true;
            }
            return false;
        }

        public bool Remove(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            EnsureInitialized();
            if (runtimeValues.Remove(value.Trim()))
            {
                Changed?.Invoke(runtimeValues);
                return true;
            }
            return false;
        }

        public void ResetRuntime()
        {
            initialized = true;
            runtimeValues.Clear();
            if (initialValues != null)
            {
                for (int i = 0; i < initialValues.Count; i++)
                {
                    string entry = initialValues[i];
                    if (!string.IsNullOrWhiteSpace(entry))
                    {
                        runtimeValues.Add(entry.Trim());
                    }
                }
            }
            Changed?.Invoke(runtimeValues);
        }

        private void EnsureInitialized()
        {
            if (!initialized)
            {
                ResetRuntime();
            }
        }

        private void OnEnable()
        {
            initialized = false;
        }
    }
}
