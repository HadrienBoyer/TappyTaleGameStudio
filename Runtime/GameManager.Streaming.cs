using System;
using System.Collections;
using System.Collections.Generic;
using TappyTale.GameEditor.Data;
using UnityEngine;

namespace TappyTale.Runtime
{
    public sealed partial class GameManager
    {
        [SerializeField] private bool streamLevels;
        [SerializeField] private bool preloadNextLevel;
        [SerializeField, Min(1)] private int placementsPerFrame = 8;

        private sealed class PreparedLevel
        {
            public LevelDefinition Definition;
            public GameObject Root;
            public GameObject Floor;
            public HotspotPlacement Arrival;
            public readonly List<GameObject> Instances = new List<GameObject>();
            public bool Ready;
            public bool ActivateWhenReady;
        }

        private HotspotRuntimeBinding streamedPlayer;
        private PreparedLevel prepared;
        private Coroutine preparation;
        private Transform currentStreamedRoot;
        private bool committing;

        public bool IsPreparingLevel => preparation != null;
        public bool IsLevelPrepared(string levelId) =>
            prepared != null && prepared.Ready && prepared.Definition.Id == levelId;

        public void EnableLevelStreaming(bool preloadNext = false)
        {
            streamLevels = true;
            preloadNextLevel = preloadNext;
        }

        public bool PreloadLevel(string levelId)
        {
            return ScheduleLevel(database != null ? database.FindLevel(levelId) : null, false);
        }

        public bool TransitionToLevel(string levelId)
        {
            return ScheduleLevel(database != null ? database.FindLevel(levelId) : null, true);
        }

        private bool RequestTransition(LevelDefinition level) => ScheduleLevel(level, true);

        private void OnDisable()
        {
            CancelPreparedLevel();
        }

        private LevelDefinition ResolveExitLevel(TriggerDefinition trigger)
        {
            if (database == null || database.levels.Count == 0) return null;
            return string.IsNullOrEmpty(trigger.nextLevelId)
                ? database.levels[(currentLevelIndex + 1) % database.levels.Count]
                : database.FindLevel(trigger.nextLevelId);
        }

        private bool CanRequestTransition(LevelDefinition level)
        {
            return streamLevels && streamedPlayer != null && isActiveAndEnabled && !committing &&
                level != null && database != null && database.levels.Contains(level) &&
                (prepared == null || !prepared.ActivateWhenReady);
        }

        private bool ScheduleLevel(LevelDefinition level, bool activate)
        {
            if (!CanRequestTransition(level)) return false;
            if (prepared != null && prepared.Definition == level)
            {
                prepared.ActivateWhenReady = activate;
                if (activate && prepared.Ready) preparation = StartCoroutine(ActivatePreparedNextFrame());
                return true;
            }

            if (!TryFindArrival(level, out HotspotPlacement arrival))
            {
                Debug.LogWarning("[GameManager] Cannot stream level. Expected one active arrival for the current player and valid hotspot references.", level);
                return false;
            }

            CancelPreparedLevel();
            EnsureSpawnedRoot();
            var root = new GameObject("Streaming " + level.displayName);
            root.SetActive(false);
            root.transform.SetParent(spawnedRoot, false);
            prepared = new PreparedLevel
            {
                Definition = level,
                Root = root,
                Arrival = arrival,
                ActivateWhenReady = activate
            };
            preparation = StartCoroutine(PrepareLevel(prepared));
            return true;
        }

        private bool TryFindArrival(LevelDefinition level, out HotspotPlacement arrival)
        {
            arrival = null;
            if (database == null || !database.levels.Contains(level) ||
                level.columns < 1 || level.rows < 1 || !(level.cellSize > 0f) ||
                float.IsInfinity(level.cellSize) || level.placements == null) return false;
            database.BuildLookupCache();

            foreach (HotspotPlacement placement in level.placements)
            {
                if (placement == null || !placement.enabled) continue;
                HotspotDefinition definition = database.FindHotspot(placement.definitionId);
                if (definition == null || placement.x < 0 || placement.x >= level.columns ||
                    placement.y < 0 || placement.y >= level.rows) return false;
                if (definition is not PlayerDefinition || !definition.spawnAtRuntime) continue;
                if (arrival != null || definition != streamedPlayer.Definition) return false;
                arrival = placement;
            }

            return arrival != null;
        }

        private void PreloadNextLevelIfEnabled()
        {
            if (!preloadNextLevel || streamedPlayer == null || database.levels.Count < 2 || currentLevelIndex < 0)
                return;

            ScheduleLevel(database.levels[(currentLevelIndex + 1) % database.levels.Count], false);
        }

        private IEnumerator ActivatePreparedNextFrame()
        {
            yield return null;
            preparation = null;
            CommitPreparedLevel();
        }

        private IEnumerator PrepareLevel(PreparedLevel pending)
        {
            yield return null;
            if (!BuildPreparedFloor(pending)) yield break;

            LevelDefinition level = pending.Definition;
            int batch = Mathf.Max(1, placementsPerFrame);
            for (int i = 0; i < level.placements.Count; i++)
            {
                if (!PreparePlacement(pending, level.placements[i])) yield break;
                if ((i + 1) % batch == 0) yield return null;
            }

            preparation = null;
            pending.Ready = true;
            if (pending.ActivateWhenReady) CommitPreparedLevel();
        }

        private bool BuildPreparedFloor(PreparedLevel pending)
        {
            try
            {
                if (spawnRuntimeFloor) pending.Floor = BuildRuntimeFloor(pending.Definition, pending.Root.transform);
                return true;
            }
            catch (Exception exception)
            {
                FailPreparation(exception);
                return false;
            }
        }

        private bool PreparePlacement(PreparedLevel pending, HotspotPlacement placement)
        {
            if (placement == null || !placement.enabled || placement == pending.Arrival) return true;
            try
            {
                HotspotDefinition definition = database.FindHotspot(placement.definitionId);
                if (definition == null) throw new InvalidOperationException("A hotspot disappeared during level preparation.");
                if (definition.spawnAtRuntime)
                    pending.Instances.Add(SpawnHotspot(pending.Definition, placement, definition, pending.Root.transform, false));
                return true;
            }
            catch (Exception exception)
            {
                FailPreparation(exception);
                return false;
            }
        }

        private void FailPreparation(Exception exception)
        {
            preparation = null;
            CancelPreparedLevel();
            Debug.LogException(exception, this);
        }

        private void CancelPreparedLevel()
        {
            if (preparation != null) StopCoroutine(preparation);
            preparation = null;
            if (prepared?.Root != null) Destroy(prepared.Root);
            prepared = null;
        }

        private void CommitPreparedLevel()
        {
            PreparedLevel next = prepared;
            if (next == null || !next.Ready) return;
            if (streamedPlayer == null || !TryFindArrival(next.Definition, out HotspotPlacement arrival) || arrival != next.Arrival)
            {
                CancelPreparedLevel();
                return;
            }

            committing = true;
            prepared = null;
            try
            {
                foreach (GameObject instance in spawnedInstances)
                {
                    if (instance == null) continue;
                    instance.SetActive(false);
                    Destroy(instance);
                }
                if (spawnedFloorObject != null)
                {
                    spawnedFloorObject.SetActive(false);
                    Destroy(spawnedFloorObject);
                }
                if (currentStreamedRoot != null)
                {
                    currentStreamedRoot.gameObject.SetActive(false);
                    Destroy(currentStreamedRoot.gameObject);
                }

                LevelDefinition level = next.Definition;
                Transform player = streamedPlayer.transform;
                Vector3 position = level.origin + new Vector3(arrival.x * level.cellSize, 0f, arrival.y * level.cellSize) +
                    streamedPlayer.Definition.worldOffset;
                if (streamedPlayer.Definition.prefab == null) position += Vector3.up * 0.75f;
                var controller = player.GetComponent<CharacterController>();
                bool controllerEnabled = controller != null && controller.enabled;
                if (controllerEnabled) controller.enabled = false;
                player.SetPositionAndRotation(position, Quaternion.Euler(0f, arrival.rotationQuarterTurns * 90f, 0f));
                if (controllerEnabled) controller.enabled = true;
                streamedPlayer.SetPlacement(arrival);

                currentLevel = level;
                currentLevelIndex = database.levels.IndexOf(level);
                currentStreamedRoot = next.Root.transform;
                spawnedInstances = next.Instances;
                spawnedFloorObject = next.Floor;
                next.Root.SetActive(true);

                if (feedbackPalette != null && feedbackPalette.onHotspotSpawn != null)
                {
                    foreach (GameObject instance in spawnedInstances)
                        if (instance != null) PlayFeedback(feedbackPalette.onHotspotSpawn, instance.transform.position, instance.transform);
                }
                PublishLevelLoaded(level);
            }
            finally
            {
                committing = false;
            }
            PreloadNextLevelIfEnabled();
        }
    }
}
