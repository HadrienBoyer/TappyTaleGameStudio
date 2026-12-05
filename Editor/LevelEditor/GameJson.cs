using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TappyTale.GameEditor.Data;
using UnityEditor;
using UnityEngine;

namespace TappyTale.LevelEditor
{
    // Explicit portable DTOs: no Unity instance IDs are written to the JSON.
    // Asset references use project GUIDs; they resolve when the referenced assets exist in the project.
    public static class GameJson
    {
        [Serializable]
        private sealed class Bundle
        {
            public int schemaVersion;
            public string gameTitle;
            public List<LevelRecord> levels = new List<LevelRecord>();
            public List<HotspotRecord> hotspots = new List<HotspotRecord>();
            public List<ItemRecord> items;
        }

        [Serializable]
        private sealed class ItemRecord
        {
            public string id, name, displayName, description;
            public ItemKind kind;
        }

        [Serializable]
        private sealed class LevelRecord
        {
            public string id, name, displayName, description;
            public int columns, rows;
            public float cellSize;
            public Vector3 origin;
            public List<HotspotPlacement> placements = new List<HotspotPlacement>();
        }

        [Serializable]
        private sealed class HotspotRecord
        {
            public string id, name, displayName, description, prefabGuid, iconGuid, audioGuid;
            public HotspotKind kind;
            public Color editorColor;
            public Vector3 worldOffset;
            public bool spawnAtRuntime;
            public int maxHealth, attackDamage, contactDamage, rewardCoins, amount;
            public float moveSpeed, delaySeconds;
            public string phaseDescription, requiredKeyId, eventKey, itemKey, dialogue, nextLevelId, itemId, typedRequiredKeyId;
            public InteractableAction interactableAction;
            public PickableAction pickableAction;
            public TriggerAction triggerAction;
            public bool oneShot;
        }

        public static void Export(GameDatabase database, string path)
        {
            if (database == null) throw new ArgumentNullException(nameof(database));
            var bundle = new Bundle
            {
                schemaVersion = 2,
                gameTitle = database.gameTitle,
                items = database.items.Where(item => item != null).Select(item => new ItemRecord
                {
                    id = item.Id, name = item.name, displayName = item.displayName,
                    description = item.description, kind = item.kind
                }).ToList()
            };
            foreach (var level in database.levels.Where(v => v != null))
            {
                bundle.levels.Add(new LevelRecord
                {
                    id = level.Id, name = level.name, displayName = level.displayName,
                    description = level.description, columns = level.columns, rows = level.rows,
                    cellSize = level.cellSize, origin = level.origin,
                    placements = level.placements.Select(ClonePlacement).ToList()
                });
            }
            foreach (var definition in database.AllHotspots()) bundle.hotspots.Add(ToRecord(definition));
            File.WriteAllText(path, JsonUtility.ToJson(bundle, true));
            AssetDatabase.Refresh();
        }

        public static void Import(GameDatabase database, string path)
        {
            if (database == null) throw new ArgumentNullException(nameof(database));
            var bundle = JsonUtility.FromJson<Bundle>(File.ReadAllText(path));
            ValidateImport(database, bundle);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Import Game JSON");
            try
            {
                ApplyBundle(database, bundle);
                Undo.CollapseUndoOperations(group);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                database.InvalidateCache();
                throw;
            }
        }

        private static void ApplyBundle(GameDatabase database, Bundle bundle)
        {
            Undo.RecordObject(database, "Import Game JSON");
            database.gameTitle = bundle.gameTitle;
            if (bundle.schemaVersion == 2)
            {
                foreach (var record in bundle.items)
                {
                    ItemDefinition item = database.FindItem(record.id);
                    if (item == null)
                    {
                        item = GameAssetUtility.Create<ItemDefinition>(string.IsNullOrWhiteSpace(record.name) ? "Item" : record.name);
                        item.SetIdForImport(record.id);
                        database.items.Add(item);
                    }

                    Undo.RecordObject(item, "Import Item");
                    item.name = record.name;
                    item.displayName = record.displayName;
                    item.description = record.description;
                    item.kind = record.kind;
                    EditorUtility.SetDirty(item);
                }
            }

            foreach (var record in bundle.hotspots)
            {
                var definition = database.FindHotspot(record.id);
                if (definition == null)
                {
                    definition = GameAssetUtility.Create(record.kind);
                    definition.SetIdForImport(record.id);
                    GameAssetUtility.Add(database, definition);
                }
                Undo.RecordObject(definition, "Import Hotspot");
                ApplyRecord(definition, record);
                if (bundle.schemaVersion == 2)
                {
                    if (definition is PickableDefinition pickable) pickable.item = database.FindItem(record.itemId);
                    if (definition is InteractableDefinition interactable) interactable.requiredKey = database.FindItem(record.typedRequiredKeyId);
                }
                EditorUtility.SetDirty(definition);
            }
            foreach (var record in bundle.levels)
            {
                var level = database.FindLevel(record.id);
                if (level == null)
                {
                    level = GameAssetUtility.Create<LevelDefinition>(string.IsNullOrWhiteSpace(record.name) ? "Level" : record.name);
                    level.SetIdForImport(record.id);
                    database.levels.Add(level);
                }
                Undo.RecordObject(level, "Import Level");
                level.name = record.name;
                level.displayName = record.displayName;
                level.description = record.description;
                level.columns = record.columns;
                level.rows = record.rows;
                level.cellSize = record.cellSize;
                level.origin = record.origin;
                level.placements = (record.placements ?? new List<HotspotPlacement>()).Select(ClonePlacement).ToList();
                EditorUtility.SetDirty(level);
            }
            database.InvalidateCache();
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
        }

        private static void ValidateImport(GameDatabase database, Bundle bundle)
        {
            if (bundle == null || (bundle.schemaVersion != 1 && bundle.schemaVersion != 2) ||
                bundle.levels == null || bundle.hotspots == null || (bundle.schemaVersion == 2 && bundle.items == null))
                throw new InvalidDataException("Unsupported or invalid Game Editor JSON bundle.");

            var ids = new HashSet<string>();
            foreach (var record in bundle.levels)
            {
                if (record == null || string.IsNullOrWhiteSpace(record.id) || !ids.Add(record.id) ||
                    database.FindHotspot(record.id) != null || database.FindItem(record.id) != null)
                    throw new InvalidDataException("Missing, duplicate or conflicting level ID.");
                if (record.columns < 1 || record.rows < 1 || record.columns > 128 || record.rows > 128 ||
                    !(record.cellSize > 0f) || float.IsInfinity(record.cellSize))
                    throw new InvalidDataException("Invalid grid dimensions in JSON.");
            }

            var hotspotIds = new HashSet<string>(database.AllHotspots().Select(item => item.Id));
            var levelIds = new HashSet<string>(database.levels.Where(level => level != null).Select(level => level.Id));
            levelIds.UnionWith(ids);
            var itemKinds = new Dictionary<string, ItemKind>();
            foreach (var item in database.items)
                if (item != null && !string.IsNullOrEmpty(item.Id)) itemKinds[item.Id] = item.kind;

            if (bundle.schemaVersion == 2)
            {
                foreach (var record in bundle.items)
                {
                    if (record == null || string.IsNullOrWhiteSpace(record.id) || !ids.Add(record.id) ||
                        hotspotIds.Contains(record.id) || levelIds.Contains(record.id) || !Enum.IsDefined(typeof(ItemKind), record.kind))
                        throw new InvalidDataException("Invalid, duplicate or conflicting item record.");
                    itemKinds[record.id] = record.kind;
                }
            }

            foreach (var record in bundle.hotspots)
            {
                if (record == null || string.IsNullOrWhiteSpace(record.id) || !ids.Add(record.id) ||
                    levelIds.Contains(record.id) || itemKinds.ContainsKey(record.id) ||
                    !Enum.IsDefined(typeof(HotspotKind), record.kind))
                    throw new InvalidDataException("Invalid, duplicate or conflicting hotspot record.");
                var existing = database.FindHotspot(record.id);
                if (existing != null && existing.Kind != record.kind)
                    throw new InvalidDataException("Hotspot type changed for ID " + record.id);
                if (record.kind == HotspotKind.Trigger && !string.IsNullOrEmpty(record.nextLevelId) &&
                    !levelIds.Contains(record.nextLevelId))
                    throw new InvalidDataException("Unknown target level " + record.nextLevelId);
                if (bundle.schemaVersion == 2)
                {
                    if (!string.IsNullOrEmpty(record.itemId) && (record.kind != HotspotKind.Pickable ||
                        !itemKinds.ContainsKey(record.itemId)))
                        throw new InvalidDataException("Invalid item reference " + record.itemId);
                    if (!string.IsNullOrEmpty(record.typedRequiredKeyId) && (record.kind != HotspotKind.Interactable ||
                        !itemKinds.TryGetValue(record.typedRequiredKeyId, out var kind) || kind != ItemKind.Key))
                        throw new InvalidDataException("Invalid key reference " + record.typedRequiredKeyId);
                }
                hotspotIds.Add(record.id);
            }

            foreach (var record in bundle.levels)
            {
                if (record.placements == null) continue;
                var placementIds = new HashSet<string>();
                var cells = new HashSet<Vector2Int>();
                foreach (var placement in record.placements)
                {
                    if (placement == null || string.IsNullOrWhiteSpace(placement.id) || !placementIds.Add(placement.id) ||
                        !hotspotIds.Contains(placement.definitionId) || placement.x < 0 || placement.y < 0 ||
                        placement.x >= record.columns || placement.y >= record.rows ||
                        !cells.Add(new Vector2Int(placement.x, placement.y)))
                        throw new InvalidDataException("Invalid or duplicate placement in level " + record.id);
                }
            }
        }

        private static HotspotPlacement ClonePlacement(HotspotPlacement source) => new HotspotPlacement
        {
            id = source.id, definitionId = source.definitionId, x = source.x, y = source.y,
            rotationQuarterTurns = source.rotationQuarterTurns, enabled = source.enabled,
            overrideLabel = source.overrideLabel
        };

        private static string GuidOf(UnityEngine.Object asset)
        {
            return asset == null ? "" : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
        }

        private static T FromGuid<T>(string guid) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(guid)) return null;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<T>(path);
        }

        private static HotspotRecord ToRecord(HotspotDefinition def)
        {
            var record = new HotspotRecord
            {
                id = def.Id, name = def.name, displayName = def.displayName,
                description = def.description, kind = def.Kind,
                editorColor = def.editorColor, worldOffset = def.worldOffset,
                spawnAtRuntime = def.spawnAtRuntime,
                prefabGuid = GuidOf(def.prefab), iconGuid = GuidOf(def.icon)
            };
            switch (def)
            {
                case PlayerDefinition v:
                    record.maxHealth = v.maxHealth; record.moveSpeed = v.moveSpeed; record.attackDamage = v.attackDamage; break;
                case EnemyDefinition v:
                    record.maxHealth = v.maxHealth; record.moveSpeed = v.moveSpeed;
                    record.contactDamage = v.contactDamage; record.rewardCoins = v.rewardCoins; break;
                case BossDefinition v:
                    record.maxHealth = v.maxHealth; record.moveSpeed = v.moveSpeed;
                    record.contactDamage = v.contactDamage; record.rewardCoins = v.rewardCoins;
                    record.phaseDescription = v.phaseDescription; break;
                case InteractableDefinition v:
                    record.interactableAction = v.action; record.requiredKeyId = v.requiredKeyId;
                    record.typedRequiredKeyId = v.requiredKey != null ? v.requiredKey.Id : null;
                    record.eventKey = v.eventKey; record.oneShot = v.oneShot; break;
                case PickableDefinition v:
                    record.pickableAction = v.action; record.amount = v.amount; record.itemKey = v.itemKey;
                    record.itemId = v.item != null ? v.item.Id : null; break;
                case TriggerDefinition v:
                    record.triggerAction = v.action; record.dialogue = v.dialogue;
                    record.eventKey = v.eventKey; record.nextLevelId = v.nextLevelId;
                    record.audioGuid = GuidOf(v.audioClip); record.oneShot = v.oneShot;
                    record.delaySeconds = v.delaySeconds; break;
            }
            return record;
        }

        private static void ApplyRecord(HotspotDefinition def, HotspotRecord r)
        {
            def.name = r.name;
            def.displayName = r.displayName;
            def.description = r.description;
            def.editorColor = r.editorColor;
            def.worldOffset = r.worldOffset;
            def.spawnAtRuntime = r.spawnAtRuntime;
            def.prefab = FromGuid<GameObject>(r.prefabGuid);
            def.icon = FromGuid<Texture2D>(r.iconGuid);
            switch (def)
            {
                case PlayerDefinition v:
                    v.maxHealth = r.maxHealth; v.moveSpeed = r.moveSpeed; v.attackDamage = r.attackDamage; break;
                case EnemyDefinition v:
                    v.maxHealth = r.maxHealth; v.moveSpeed = r.moveSpeed;
                    v.contactDamage = r.contactDamage; v.rewardCoins = r.rewardCoins; break;
                case BossDefinition v:
                    v.maxHealth = r.maxHealth; v.moveSpeed = r.moveSpeed;
                    v.contactDamage = r.contactDamage; v.rewardCoins = r.rewardCoins;
                    v.phaseDescription = r.phaseDescription; break;
                case InteractableDefinition v:
                    v.action = r.interactableAction; v.requiredKeyId = r.requiredKeyId;
                    v.eventKey = r.eventKey; v.oneShot = r.oneShot; break;
                case PickableDefinition v:
                    v.action = r.pickableAction; v.amount = r.amount; v.itemKey = r.itemKey; break;
                case TriggerDefinition v:
                    v.action = r.triggerAction; v.dialogue = r.dialogue;
                    v.eventKey = r.eventKey; v.nextLevelId = r.nextLevelId;
                    v.audioClip = FromGuid<AudioClip>(r.audioGuid); v.oneShot = r.oneShot;
                    v.delaySeconds = r.delaySeconds; break;
            }
        }
    }
}
