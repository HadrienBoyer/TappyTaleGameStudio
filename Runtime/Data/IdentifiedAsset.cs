using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    public abstract class IdentifiedAsset : ScriptableObject
    {
        [SerializeField, HideInInspector] private string id;
        public string Id => id;
        public void EnsureId() { if (string.IsNullOrEmpty(id)) id = Guid.NewGuid().ToString("N"); }
        public void SetIdForImport(string value) { id = value; }
        protected virtual void OnValidate() => EnsureId();
    }
}
