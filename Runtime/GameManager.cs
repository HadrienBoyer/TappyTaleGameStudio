using System;
using System.Collections;
using System.Collections.Generic;
using TappyTale.GameEditor.Data;
using TappyTale.Runtime.Prototype;
using UnityEngine;

namespace TappyTale.Runtime
{
    /// <summary>
    /// Central ScriptableObject-driven GameManager for TappyTale levels.
    /// Spawns level geometry & hotspot prefabs, wires trigger/interact sensors,
    /// manages key/lock progression, and dispatches decoupled Level/Audio/Feedback SO events.
    /// </summary>
    public sealed partial class GameManager : MonoBehaviour, IHotspotRuntimeOwner
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MainTexStId = Shader.PropertyToID("_BaseMap_ST");

        [Header("Core Data (ScriptableObjects)")]
        [SerializeField] private GameDatabase database;
        [SerializeField] private LevelEventChannel eventChannel;
        [SerializeField] private AudioEventChannel audioChannel;
        [SerializeField] private FeedbackEventChannel feedbackChannel;
        [SerializeField] private PrototypeFeedbackPaletteSO feedbackPalette;

        [Header("Shared Runtime State (SO Variables & Sets)")]
        [SerializeField] private PlayerData playerData;
        [Tooltip("Used when Player Data is unassigned.")]
        [SerializeField] private IntVariable coins;
        [SerializeField] private IntVariable health;
        [SerializeField] private StringSetVariable keys;
        [SerializeField] private HotspotRuntimeSet activeHotspots;

        [Header("Level Spawning")]
        [SerializeField] private bool loadFirstLevelOnStart = true;
        [SerializeField] private bool spawnRuntimeFloor = true;
        [SerializeField] private Material floorMaterial;
        [SerializeField] private Transform spawnedRoot;

        private List<GameObject> spawnedInstances = new List<GameObject>(64);
        private GameObject spawnedFloorObject;
        private MaterialPropertyBlock floorPropertyBlock;
        private MaterialPropertyBlock fallbackPropertyBlock;
        private Material cachedFallbackMaterial;

        private LevelDefinition currentLevel;
        private int currentLevelIndex = -1;

        public PlayerData PlayerData => playerData;
        private IntVariable Health => playerData != null ? playerData.health : health;
        private IntVariable Coins => playerData != null ? playerData.coins : coins;
        private StringSetVariable Keys => playerData != null ? playerData.keys : keys;
        internal event Action PlayerDataChanged;

        public GameDatabase Database => database;
        public LevelDefinition CurrentLevel => currentLevel;
        public int CurrentLevelIndex => currentLevelIndex;
        public LevelEventChannel EventChannel => eventChannel;
        public AudioEventChannel AudioChannel => audioChannel;
        public FeedbackEventChannel FeedbackChannel => feedbackChannel;
        public PrototypeFeedbackPaletteSO FeedbackPalette => feedbackPalette;
        public HotspotRuntimeSet ActiveHotspots => activeHotspots;

        public event Action<LevelDefinition> LevelLoaded;
        internal bool PrototypeInputBlocked { get; set; }
        private bool dialogueActive;
        private int dialogueClosedFrame = -1;
        internal bool DialogueBlocksPlayer => dialogueActive || Time.frameCount == dialogueClosedFrame;

        internal void SetDialogueActive(bool active)
        {
            dialogueActive = active;
            // Advance and Interact share a binding and can run in either order.
            if (!active) dialogueClosedFrame = Time.frameCount;
        }

        internal bool TryDamagePrototypePlayer(int damage, Transform target)
        {
            if (damage <= 0 || Health == null || Health.Value <= 0 || PrototypeInputBlocked || SceneFlow.IsLoading)
                return false;

            int applied = Mathf.Min(Health.Value, damage);
            if (feedbackChannel != null)
                feedbackChannel.SpawnNumber(-applied, target, color: new Color(1f, 0.37f, 0.32f));
            Health.Set(Health.Value - applied);
            return true;
        }

        public void ConfigureReferences(
            GameDatabase db,
            LevelEventChannel levelEvents,
            AudioEventChannel audioEvents,
            FeedbackEventChannel feedbackEvents,
            PrototypeFeedbackPaletteSO palette,
            IntVariable coinsVar,
            IntVariable healthVar,
            StringSetVariable keysVar,
            HotspotRuntimeSet hotspotSet,
            Material floorMat)
        {
            coins = coinsVar;
            health = healthVar;
            keys = keysVar;
            ConfigureReferences(db, levelEvents, audioEvents, feedbackEvents, palette, null, hotspotSet, floorMat);
        }

        public void ConfigureReferences(
            GameDatabase db,
            LevelEventChannel levelEvents,
            AudioEventChannel audioEvents,
            FeedbackEventChannel feedbackEvents,
            PrototypeFeedbackPaletteSO palette,
            PlayerData data,
            HotspotRuntimeSet hotspotSet,
            Material floorMat)
        {
            playerData = data;
            database = db;
            eventChannel = levelEvents;
            audioChannel = audioEvents;
            feedbackChannel = feedbackEvents;
            feedbackPalette = palette;
            activeHotspots = hotspotSet;
            floorMaterial = floorMat;
            PlayerDataChanged?.Invoke();
        }

        private void Awake()
        {
            floorPropertyBlock = new MaterialPropertyBlock();
            fallbackPropertyBlock = new MaterialPropertyBlock();
            EnsureSpawnedRoot();
        }

        private void Start()
        {
            ResetRunState();

            if (loadFirstLevelOnStart && database != null && database.levels.Count > 0)
            {
                LoadLevelByIndex(0);
            }
        }

        private void OnDestroy()
        {
            UnloadCurrentLevel();
            if (cachedFallbackMaterial != null)
            {
                Destroy(cachedFallbackMaterial);
                cachedFallbackMaterial = null;
            }
        }

        public void ResetRunState()
        {
            if (Coins != null) Coins.ResetRuntime();
            if (Health != null) Health.ResetRuntime();
            if (Keys != null) Keys.ResetRuntime();
        }

        public void LoadLevelById(string levelId)
        {
            if (database == null)
            {
                Debug.LogError("[GameManager] GameDatabase is not assigned.", this);
                return;
            }

            LevelDefinition found = database.FindLevel(levelId);
            if (found == null)
            {
                Debug.LogWarning($"[GameManager] Level ID '{levelId}' not found in database.", this);
                return;
            }

            LoadLevel(found);
        }

        public void LoadLevelByIndex(int index)
        {
            if (database == null || database.levels.Count == 0) return;
            int clamped = ((index % database.levels.Count) + database.levels.Count) % database.levels.Count;
            LoadLevel(database.levels[clamped]);
        }

        public void LoadNextLevel()
        {
            if (database == null || database.levels.Count == 0) return;
            LoadLevelByIndex(currentLevelIndex + 1);
        }

        public void ReloadCurrentLevel()
        {
            if (currentLevel != null)
            {
                LoadLevel(currentLevel);
            }
        }

        public void UnloadCurrentLevel()
        {
            CancelPreparedLevel();
            StopAllCoroutines();
            if (streamedPlayer != null)
            {
                streamedPlayer.gameObject.SetActive(false);
                Destroy(streamedPlayer.gameObject);
                streamedPlayer = null;
            }

            for (int i = 0; i < spawnedInstances.Count; i++)
            {
                if (spawnedInstances[i] != null)
                {
                    spawnedInstances[i].SetActive(false);
                    Destroy(spawnedInstances[i]);
                }
            }
            spawnedInstances.Clear();

            if (spawnedFloorObject != null)
            {
                spawnedFloorObject.SetActive(false);
                Destroy(spawnedFloorObject);
                spawnedFloorObject = null;
            }

            if (currentStreamedRoot != null)
            {
                Destroy(currentStreamedRoot.gameObject);
                currentStreamedRoot = null;
            }

            if (activeHotspots != null)
            {
                activeHotspots.Clear();
            }
        }

        public void LoadLevel(LevelDefinition level)
        {
            if (streamLevels && streamedPlayer != null)
            {
                RequestTransition(level);
                return;
            }

            LoadLevelImmediately(level);
            PreloadNextLevelIfEnabled();
        }

        private void LoadLevelImmediately(LevelDefinition level)
        {
            if (level == null || database == null)
            {
                Debug.LogError("[GameManager] Cannot load level: LevelDefinition or GameDatabase is null.", this);
                return;
            }

            EnsureSpawnedRoot();
            UnloadCurrentLevel();

            currentLevel = level;
            currentLevelIndex = database.levels.IndexOf(level);
            database.BuildLookupCache();

            if (spawnRuntimeFloor)
            {
                spawnedFloorObject = BuildRuntimeFloor(level, spawnedRoot);
            }

            bool playerHealthInitialized = false;

            for (int i = 0; i < level.placements.Count; i++)
            {
                HotspotPlacement placement = level.placements[i];
                if (placement == null || !placement.enabled) continue;

                HotspotDefinition definition = database.FindHotspot(placement.definitionId);
                if (definition == null)
                {
                    Debug.LogWarning($"[GameManager] Missing hotspot definition '{placement.definitionId}' in level '{level.displayName}'.", level);
                    continue;
                }

                if (!definition.spawnAtRuntime) continue;

                GameObject instance = SpawnHotspot(level, placement, definition, spawnedRoot);
                if (instance == null) continue;

                if (streamLevels && streamedPlayer == null && definition is PlayerDefinition)
                {
                    streamedPlayer = instance.GetComponent<HotspotRuntimeBinding>();
                    instance.transform.SetParent(transform, true);
                }
                else
                {
                    spawnedInstances.Add(instance);
                }

                if (!playerHealthInitialized && definition is PlayerDefinition playerDef && Health != null)
                {
                    Health.Set(Mathf.Max(1, playerDef.maxHealth));
                    playerHealthInitialized = true;
                }
            }

            PublishLevelLoaded(level);
        }

        private void PublishLevelLoaded(LevelDefinition level)
        {
            LevelLoaded?.Invoke(level);

            if (eventChannel != null)
            {
                eventChannel.Raise("level.loaded:" + level.Id);
                eventChannel.Raise("level.title:" + level.displayName);
            }

            if (feedbackPalette != null && feedbackPalette.onLevelLoaded != null)
            {
                Vector3 center = level.origin + new Vector3((level.columns - 1) * level.cellSize * 0.5f, 0f, (level.rows - 1) * level.cellSize * 0.5f);
                PlayFeedback(feedbackPalette.onLevelLoaded, center, null);
            }
        }

        private GameObject SpawnHotspot(LevelDefinition level, HotspotPlacement placement, HotspotDefinition definition, Transform parent, bool playFeedback = true)
        {
            Vector3 cellPos = level.origin + new Vector3(placement.x * level.cellSize, 0f, placement.y * level.cellSize);
            Vector3 position = cellPos + definition.worldOffset;
            Quaternion rotation = Quaternion.Euler(0f, placement.rotationQuarterTurns * 90f, 0f);
            string label = !string.IsNullOrEmpty(placement.overrideLabel) ? placement.overrideLabel : definition.displayName;

            GameObject instance;
            if (definition.prefab != null)
            {
                instance = Instantiate(definition.prefab, position, rotation, parent);
            }
            else
            {
                instance = CreateFallbackVisual(definition, level.cellSize, position, rotation, parent);
            }

            instance.name = $"{label} [{placement.x},{placement.y}]";

            HotspotRuntimeBinding binding = instance.GetComponent<HotspotRuntimeBinding>();
            if (binding == null)
            {
                binding = instance.AddComponent<HotspotRuntimeBinding>();
            }
            binding.Initialize(this, definition, placement, activeHotspots);

            ConfigureHotspotSensorsAndJuice(instance, binding, definition, level.cellSize);
            if (feedbackPalette != null && feedbackPalette.mapMarkers != null)
                PrototypeMapMarker.Create(feedbackPalette.mapMarkers, definition, instance.transform, cellPos, level.cellSize);

            if (playFeedback && feedbackPalette != null && feedbackPalette.onHotspotSpawn != null)
            {
                PlayFeedback(feedbackPalette.onHotspotSpawn, position, instance.transform);
            }

            return instance;
        }

        private void ConfigureHotspotSensorsAndJuice(GameObject instance, HotspotRuntimeBinding binding, HotspotDefinition definition, float cellSize)
        {
            float sensorRadius = Mathf.Clamp(cellSize * 0.42f, 0.75f, 2.2f);

            switch (definition.Kind)
            {
                case HotspotKind.Pickable:
                {
                    HotspotTriggerSensor sensor = instance.GetComponent<HotspotTriggerSensor>();
                    if (sensor == null) sensor = instance.AddComponent<HotspotTriggerSensor>();
                    sensor.Configure(binding, HotspotSensorMode.AutoEnter, sensorRadius);

                    TransformPunch punch = instance.GetComponent<TransformPunch>();
                    if (punch == null) punch = instance.AddComponent<TransformPunch>();
                    punch.ConfigureIdleBob(true, 0.14f, 2.6f, 65f);
                    break;
                }
                case HotspotKind.Trigger:
                {
                    HotspotTriggerSensor sensor = instance.GetComponent<HotspotTriggerSensor>();
                    if (sensor == null) sensor = instance.AddComponent<HotspotTriggerSensor>();
                    sensor.Configure(binding, HotspotSensorMode.AutoEnter, sensorRadius);
                    break;
                }
                case HotspotKind.Interactable:
                {
                    HotspotTriggerSensor sensor = instance.GetComponent<HotspotTriggerSensor>();
                    if (sensor == null) sensor = instance.AddComponent<HotspotTriggerSensor>();
                    sensor.Configure(binding, HotspotSensorMode.InteractPrompt, sensorRadius * 1.2f);
                    break;
                }
                case HotspotKind.Enemy:
                case HotspotKind.Boss:
                {
                    if (instance.GetComponent<TransformPunch>() == null)
                    {
                        instance.AddComponent<TransformPunch>();
                    }
                    break;
                }
            }
        }

        private GameObject BuildRuntimeFloor(LevelDefinition level, Transform parent)
        {
            float width = level.columns * level.cellSize;
            float depth = level.rows * level.cellSize;
            Vector3 center = level.origin + new Vector3((level.columns - 1) * level.cellSize * 0.5f, -0.1f, (level.rows - 1) * level.cellSize * 0.5f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = $"RuntimeFloor [{level.columns}x{level.rows}]";
            floor.transform.SetParent(parent, false);
            floor.transform.position = center;
            floor.transform.localScale = new Vector3(width, 0.2f, depth);

            MeshRenderer renderer = floor.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                if (floorMaterial != null)
                {
                    renderer.sharedMaterial = floorMaterial;
                    renderer.GetPropertyBlock(floorPropertyBlock);
                    floorPropertyBlock.SetVector(MainTexStId, new Vector4(level.columns, level.rows, 0f, 0f));
                    renderer.SetPropertyBlock(floorPropertyBlock);
                }
                else
                {
                    renderer.sharedMaterial = GetOrCreateFallbackMaterial();
                    renderer.GetPropertyBlock(floorPropertyBlock);
                    Color floorCol = new Color(0.22f, 0.24f, 0.28f, 1f);
                    floorPropertyBlock.SetColor(BaseColorId, floorCol);
                    floorPropertyBlock.SetColor(ColorId, floorCol);
                    renderer.SetPropertyBlock(floorPropertyBlock);
                }
            }

            return floor;
        }

        private GameObject CreateFallbackVisual(HotspotDefinition definition, float cellSize, Vector3 position, Quaternion rotation, Transform parent)
        {
            bool isCharacter =
                definition.Kind == HotspotKind.Player ||
                definition.Kind == HotspotKind.Enemy ||
                definition.Kind == HotspotKind.Boss;

            GameObject go = GameObject.CreatePrimitive(isCharacter ? PrimitiveType.Capsule : PrimitiveType.Sphere);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position + Vector3.up * 0.75f, rotation);

            float width = Mathf.Clamp(cellSize * 0.45f, 0.5f, 1.2f);
            go.transform.localScale = isCharacter ? new Vector3(width, 1f, width) : Vector3.one * width;

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = GetOrCreateFallbackMaterial();
                renderer.GetPropertyBlock(fallbackPropertyBlock);
                Color col = definition.editorColor;
                col.a = 1f;
                fallbackPropertyBlock.SetColor(BaseColorId, col);
                fallbackPropertyBlock.SetColor(ColorId, col);
                renderer.SetPropertyBlock(fallbackPropertyBlock);
            }

            return go;
        }

        private Material GetOrCreateFallbackMaterial()
        {
            if (cachedFallbackMaterial != null) return cachedFallbackMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            cachedFallbackMaterial = new Material(shader) { name = "TappyTale_RuntimeFallback" };
            return cachedFallbackMaterial;
        }

        public bool TryActivateHotspot(HotspotRuntimeBinding binding)
        {
            if (binding == null || binding.Definition == null || PrototypeInputBlocked || SceneFlow.IsLoading) return false;

            switch (binding.Definition)
            {
                case PickableDefinition pickable:
                    return HandlePickable(pickable, binding);
                case InteractableDefinition interactable:
                    return HandleInteractable(interactable, binding);
                case TriggerDefinition trigger:
                    if (streamLevels && streamedPlayer != null && trigger.action == TriggerAction.EndLevel &&
                        !CanRequestTransition(ResolveExitLevel(trigger))) return false;
                    StartCoroutine(ExecuteTriggerRoutine(trigger, binding));
                    return true;
                default:
                    return false;
            }
        }

        private bool HandlePickable(PickableDefinition pickable, HotspotRuntimeBinding binding)
        {
            Vector3 pos = binding.transform.position;
            string key = pickable.ResolveItemKey(binding.DisplayLabel);
            FeedbackCueSO cue = feedbackPalette != null ? feedbackPalette.onPickupCoin : null;

            switch (pickable.EffectiveAction)
            {
                case PickableAction.Coins:
                    if (Coins != null) Coins.Set(Coins.Value + pickable.amount);
                    cue = feedbackPalette != null ? feedbackPalette.onPickupCoin : null;
                    break;
                case PickableAction.Health:
                    if (Health != null) Health.Set(Health.Value + pickable.amount);
                    cue = feedbackPalette != null ? feedbackPalette.onPickupHealth : null;
                    break;
                case PickableAction.Key:
                    if (Keys != null) Keys.Add(key);
                    cue = feedbackPalette != null ? feedbackPalette.onPickupKey : null;
                    break;
                case PickableAction.Chest:
                    if (Coins != null) Coins.Set(Coins.Value + Mathf.Max(1, pickable.amount));
                    cue = feedbackPalette != null ? feedbackPalette.onInteractSuccess : null;
                    break;
                default:
                    cue = feedbackPalette != null ? feedbackPalette.onPickupCoin : null;
                    break;
            }

            PlayFeedback(cue, pos, null);
            if (feedbackChannel != null)
            {
                switch (pickable.EffectiveAction)
                {
                    case PickableAction.Coins:
                        feedbackChannel.SpawnNumber(pickable.amount, binding.transform, true, new Color(1f, 0.84f, 0.38f));
                        break;
                    case PickableAction.Health:
                        feedbackChannel.SpawnNumber(pickable.amount, binding.transform, true, new Color(0.42f, 1f, 0.64f));
                        break;
                    case PickableAction.Chest:
                        feedbackChannel.SpawnNumber(Mathf.Max(1, pickable.amount), binding.transform, true, new Color(1f, 0.84f, 0.38f));
                        break;
                    default:
                        feedbackChannel.SpawnWords(binding.DisplayLabel, binding.transform);
                        break;
                }
            }

            if (eventChannel != null)
            {
                eventChannel.Raise("pickup:" + key);
            }

            Destroy(binding.gameObject);
            return true;
        }

        private bool HandleInteractable(InteractableDefinition interactable, HotspotRuntimeBinding binding)
        {
            Vector3 pos = binding.transform.position;
            string eventKey = !string.IsNullOrEmpty(interactable.eventKey) ? interactable.eventKey : binding.DisplayLabel;

            if (!string.IsNullOrEmpty(interactable.RequiredKeyId))
            {
                bool hasKey = Keys != null && Keys.Contains(interactable.RequiredKeyId);
                if (!hasKey)
                {
                    if (feedbackPalette != null)
                    {
                        PlayFeedback(feedbackPalette.onInteractLocked, pos, binding.transform);
                    }
                    if (feedbackChannel != null)
                        feedbackChannel.SpawnWords("LOCKED", binding.transform, new Color(1f, 0.48f, 0.4f));
                    if (eventChannel != null)
                    {
                        eventChannel.Raise("interact.locked:" + interactable.RequiredKeyId);
                    }
                    return false;
                }
            }

            if (interactable.action == InteractableAction.Bonus && Coins != null)
            {
                Coins.Set(Coins.Value + 5);
                if (feedbackChannel != null)
                    feedbackChannel.SpawnNumber(5, binding.transform, true, new Color(1f, 0.84f, 0.38f));
            }
            else if (interactable.action == InteractableAction.Key && Keys != null)
            {
                Keys.Add(eventKey);
            }

            if (feedbackPalette != null)
            {
                PlayFeedback(feedbackPalette.onInteractSuccess, pos, binding.transform);
            }

            if (feedbackChannel != null && interactable.action != InteractableAction.Bonus)
                feedbackChannel.SpawnWords(binding.DisplayLabel, binding.transform);
            if (eventChannel != null)
            {
                eventChannel.Raise("interact:" + eventKey);
            }

            if (interactable.action == InteractableAction.Door)
            {
                Destroy(binding.gameObject, 0.2f);
            }

            return true;
        }

        private IEnumerator ExecuteTriggerRoutine(TriggerDefinition trigger, HotspotRuntimeBinding binding)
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

            if (binding == null || !binding.isActiveAndEnabled || PrototypeInputBlocked || SceneFlow.IsLoading) yield break;

            Vector3 pos = binding.transform.position;
            Transform targetTransform = binding != null ? binding.transform : null;

            if (trigger.audioClip != null && audioChannel != null)
            {
                audioChannel.PlayClip(trigger.audioClip, pos, 1f);
            }
            else if (feedbackPalette != null)
            {
                PlayFeedback(feedbackPalette.onTriggerActivated, pos, targetTransform);
            }

            if (eventChannel != null)
            {
                eventChannel.Raise($"trigger:{trigger.action}:{trigger.eventKey}");
                if (trigger.action == TriggerAction.Dialogue && !string.IsNullOrEmpty(trigger.dialogue))
                {
                    eventChannel.Raise("dialogue:" + trigger.dialogue, binding.DialogueFocus);
                }
            }

            if (trigger.action == TriggerAction.EndLevel)
            {
                if (streamLevels && streamedPlayer != null)
                {
                    RequestTransition(ResolveExitLevel(trigger));
                }
                else if (!string.IsNullOrEmpty(trigger.nextLevelId))
                {
                    LoadLevelById(trigger.nextLevelId);
                }
                else
                {
                    LoadNextLevel();
                }
            }
        }

        public void NotifyHotspotDefeated(HotspotRuntimeBinding binding)
        {
            if (binding == null) return;

            Vector3 pos = binding.transform.position;
            int reward = 0;
            if (binding.Definition is EnemyDefinition enemy) reward = enemy.rewardCoins;
            else if (binding.Definition is BossDefinition boss) reward = boss.rewardCoins;

            if (reward > 0 && Coins != null)
            {
                Coins.Set(Coins.Value + reward);
            }

            if (feedbackPalette != null)
            {
                PlayFeedback(feedbackPalette.onEnemyDefeated, pos, null);
            }

            if (eventChannel != null)
            {
                eventChannel.Raise("defeated:" + binding.DisplayLabel);
                if (binding.Definition is BossDefinition && database != null && currentLevelIndex >= 0 &&
                    currentLevelIndex == database.levels.Count - 1)
                    eventChannel.Raise("prototype.won");
            }

            Destroy(binding.gameObject);
        }

        public void PlayFeedback(FeedbackCueSO cue, Vector3 position, Transform target = null)
        {
            if (cue == null || feedbackChannel == null) return;
            feedbackChannel.Play(cue, position, target);
        }

        private void EnsureSpawnedRoot()
        {
            if (spawnedRoot != null) return;
            var rootGo = new GameObject("SpawnedLevel");
            rootGo.transform.SetParent(transform, false);
            spawnedRoot = rootGo.transform;
        }
    }
}
