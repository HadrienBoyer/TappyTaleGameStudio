using System;
using System.Collections.Generic;
using System.IO;
using TappyTale.GameEditor.Data;
using UnityEditor;
using UnityEngine;

namespace TappyTale.LevelEditor
{
    public static class GameAssetUtility
    {
        public const string ProjectRoot = "Assets/TappyTaleGameStudio";
        public const string Root = ProjectRoot + "/GameData";
        public static string AssetFolder => Root + "/Generated";

        public static void EnsureFolder()
        {
            EnsurePath(Root);
            EnsurePath(AssetFolder);
        }

        internal static void EnsurePath(string path)
        {
            string current = "Assets";
            string[] segments = path.Split('/');
            for (int i = 1; i < segments.Length; i++)
            {
                string next = current + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, segments[i]);
                current = next;
            }
        }

        public static T Create<T>(string title) where T : IdentifiedAsset
        {
            EnsureFolder();
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = title;
            asset.EnsureId();
            string path = AssetDatabase.GenerateUniqueAssetPath(AssetFolder + "/" + SafeName(title) + ".asset");
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            Undo.RegisterCreatedObjectUndo(asset, "Create " + title);
            return asset;
        }

        public static HotspotDefinition Create(HotspotKind kind)
        {
            HotspotDefinition result;
            switch (kind)
            {
                case HotspotKind.Player: result = Create<PlayerDefinition>("Player"); break;
                case HotspotKind.Enemy: result = Create<EnemyDefinition>("Enemy"); break;
                case HotspotKind.Boss: result = Create<BossDefinition>("Boss"); break;
                case HotspotKind.Interactable: result = Create<InteractableDefinition>("Interactable"); break;
                case HotspotKind.Pickable: result = Create<PickableDefinition>("Pickable"); break;
                default: result = Create<TriggerDefinition>("Trigger"); break;
            }
            result.displayName = result.name;
            EditorUtility.SetDirty(result);
            return result;
        }

        public static T Duplicate<T>(T original) where T : IdentifiedAsset
        {
            if (original == null) return null;
            EnsureFolder();
            var copy = UnityEngine.Object.Instantiate(original);
            copy.name = original.name + " Copy";
            copy.SetIdForImport(Guid.NewGuid().ToString("N"));
            if (copy is LevelDefinition level)
                foreach (var placement in level.placements) placement.id = Guid.NewGuid().ToString("N");
            string path = AssetDatabase.GenerateUniqueAssetPath(AssetFolder + "/" + SafeName(copy.name) + ".asset");
            AssetDatabase.CreateAsset(copy, path);
            Undo.RegisterCreatedObjectUndo(copy, "Duplicate " + original.name);
            AssetDatabase.SaveAssets();
            return copy;
        }

        public static void Delete(IdentifiedAsset asset)
        {
            if (asset == null) return;
            string path = AssetDatabase.GetAssetPath(asset);
            if (string.IsNullOrEmpty(path)) return;
            Undo.DestroyObjectImmediate(asset);
            AssetDatabase.SaveAssets();
        }

        private static string SafeName(string value)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
            return value.Replace('/', '_').Replace('\\', '_');
        }

        public static void Add(GameDatabase db, HotspotDefinition definition)
        {
            Undo.RecordObject(db, "Add Hotspot");
            switch (definition)
            {
                case PlayerDefinition v: db.players.Add(v); break;
                case EnemyDefinition v: db.enemies.Add(v); break;
                case BossDefinition v: db.bosses.Add(v); break;
                case InteractableDefinition v: db.interactables.Add(v); break;
                case PickableDefinition v: db.pickables.Add(v); break;
                case TriggerDefinition v: db.triggers.Add(v); break;
            }
            db.InvalidateCache();
            EditorUtility.SetDirty(db);
        }

        public static void Remove(GameDatabase db, HotspotDefinition definition)
        {
            Undo.RecordObject(db, "Remove Hotspot");
            switch (definition)
            {
                case PlayerDefinition v: db.players.Remove(v); break;
                case EnemyDefinition v: db.enemies.Remove(v); break;
                case BossDefinition v: db.bosses.Remove(v); break;
                case InteractableDefinition v: db.interactables.Remove(v); break;
                case PickableDefinition v: db.pickables.Remove(v); break;
                case TriggerDefinition v: db.triggers.Remove(v); break;
            }
            db.InvalidateCache();
            EditorUtility.SetDirty(db);
        }
    }
}
