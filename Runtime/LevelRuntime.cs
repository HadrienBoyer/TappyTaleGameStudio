using System;
using System.Collections;
using System.Collections.Generic;
using TappyTale.GameEditor.Data;
using UnityEngine;

namespace TappyTale.Runtime
{
    /// <summary>
    /// Legacy lightweight level runner kept for backward compatibility with Demo scenes and editor validation.
    /// For full SO-driven gameplay, pooling, keys/locks, and feedback, prefer <see cref="GameManager"/>.
    /// </summary>
    public sealed class LevelRuntime : MonoBehaviour, IHotspotRuntimeOwner
    {
        [SerializeField] private GameDatabase database;
        [SerializeField] private LevelEventChannel eventChannel;
        [SerializeField] private IntVariable coins;
        [SerializeField] private IntVariable health;
        [SerializeField] private bool loadFirstLevelOnStart = true;
        [SerializeField] private Transform spawnedRoot;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private LevelDefinition currentLevel;

        public LevelDefinition CurrentLevel => currentLevel;
        public event Action<LevelDefinition> LevelLoaded;

        private void Start()
        {
            if (coins != null) coins.ResetRuntime();
            if (health != null) health.ResetRuntime();

            if (loadFirstLevelOnStart && database != null && database.levels.Count > 0)
            {
                LoadLevel(database.levels[0]);
            }
            else
            {
                Debug.Log("No level loaded.", this);
            }
        }

        public void LoadLevelById(string levelId)
        {
            if (database == null)
            {
                Debug.LogError("GameDatabase is not assigned.", this);
                return;
            }
            LoadLevel(database.FindLevel(levelId));
        }

        public void LoadLevel(LevelDefinition level)
        {
            if (level == null || database == null)
            {
                Debug.LogError("Level or database missing.", this);
                return;
            }

            StopAllCoroutines();

            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null) Destroy(spawned[i]);
            }
            spawned.Clear();

            currentLevel = level;
            database.BuildLookupCache();

            for (int i = 0; i < level.placements.Count; i++)
            {
                HotspotPlacement placement = level.placements[i];
                if (placement == null || !placement.enabled) continue;

                HotspotDefinition definition = database.FindHotspot(placement.definitionId);
                if (definition == null)
                {
                    Debug.LogWarning($"Missing hotspot {placement.definitionId} in {level.name}", level);
                    continue;
                }

                if (!definition.spawnAtRuntime || definition.prefab == null) continue;

                Vector3 position = level.origin + new Vector3(placement.x * level.cellSize, 0f, placement.y * level.cellSize) + definition.worldOffset;
                Quaternion rotation = Quaternion.Euler(0f, placement.rotationQuarterTurns * 90f, 0f);
                GameObject instance = Instantiate(definition.prefab, position, rotation, spawnedRoot);
                string label = !string.IsNullOrEmpty(placement.overrideLabel) ? placement.overrideLabel : definition.displayName;
                instance.name = $"{label} [{placement.x},{placement.y}]";

                HotspotRuntimeBinding binding = instance.GetComponent<HotspotRuntimeBinding>();
                if (binding == null) binding = instance.AddComponent<HotspotRuntimeBinding>();
                binding.Initialize(this, definition, placement, null);
                spawned.Add(instance);
            }

            LevelLoaded?.Invoke(level);
            if (eventChannel != null)
            {
                eventChannel.Raise("level.loaded:" + level.Id);
            }
        }

        public bool TryActivateHotspot(HotspotRuntimeBinding binding)
        {
            if (binding == null || binding.Definition == null) return false;
            HotspotDefinition definition = binding.Definition;
            GameObject source = binding.gameObject;

            switch (definition)
            {
                case TriggerDefinition trigger:
                    StartCoroutine(ExecuteTrigger(trigger, binding));
                    return true;
                case PickableDefinition pickable:
                    if (pickable.action == PickableAction.Coins && coins != null) coins.Set(coins.Value + pickable.amount);
                    if (pickable.action == PickableAction.Health && health != null) health.Set(health.Value + pickable.amount);
                    if (eventChannel != null) eventChannel.Raise("pickup:" + pickable.itemKey);
                    if (source != null) Destroy(source);
                    return true;
                case InteractableDefinition interactable:
                    if (eventChannel != null) eventChannel.Raise("interact:" + interactable.eventKey);
                    return true;
                default:
                    return false;
            }
        }

        public void NotifyHotspotDefeated(HotspotRuntimeBinding binding)
        {
            if (binding == null) return;
            Destroy(binding.gameObject);
        }

        private IEnumerator ExecuteTrigger(TriggerDefinition trigger, HotspotRuntimeBinding source)
        {
            if (trigger.delaySeconds > 0f)
            {
                float elapsed = 0f;
                while (elapsed < trigger.delaySeconds)
                {
                    elapsed += Time.deltaTime;
                    yield return null;
                }
            }

            if (trigger.action == TriggerAction.Sfx && trigger.audioClip != null)
            {
                AudioSource.PlayClipAtPoint(trigger.audioClip, source != null ? source.transform.position : transform.position);
            }

            if (trigger.action == TriggerAction.EndLevel && !string.IsNullOrEmpty(trigger.nextLevelId))
            {
                LoadLevelById(trigger.nextLevelId);
            }

            if (eventChannel != null)
            {
                eventChannel.Raise($"trigger:{trigger.action}:{trigger.eventKey}");
                if (trigger.action == TriggerAction.Dialogue)
                {
                    eventChannel.Raise("dialogue:" + trigger.dialogue, source != null ? source.DialogueFocus : null);
                }
            }
        }
    }
}
