using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    public abstract class RuntimeSet<T> : ScriptableObject
    {
        [NonSerialized] private readonly List<T> items = new List<T>(32);

        public IReadOnlyList<T> Items => items;
        public int Count => items.Count;

        public event Action Changed;

        public void Add(T item)
        {
            if (item == null || items.Contains(item)) return;
            items.Add(item);
            Changed?.Invoke();
        }

        public void Remove(T item)
        {
            if (item == null) return;
            if (items.Remove(item))
            {
                Changed?.Invoke();
            }
        }

        public void Clear()
        {
            if (items.Count == 0) return;
            items.Clear();
            Changed?.Invoke();
        }

        private void OnEnable()
        {
            items.Clear();
        }
    }
}
