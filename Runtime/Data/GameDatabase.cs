using System;
using System.Collections.Generic;
using UnityEngine;

namespace TappyTale.GameEditor.Data
{
    [Icon("Packages/com.tappytale.gamestudio/Editor/Studio/Icons/GameDatabase.png")]
    [CreateAssetMenu(menuName = "Tappy Tale/Game Editor/Database")]
    public sealed class GameDatabase : IdentifiedAsset
    {
        public string gameTitle = "Untitled Game";
        public List<LevelDefinition> levels = new List<LevelDefinition>();
        public List<PlayerDefinition> players = new List<PlayerDefinition>();
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        public List<BossDefinition> bosses = new List<BossDefinition>();
        public List<InteractableDefinition> interactables = new List<InteractableDefinition>();
        public List<PickableDefinition> pickables = new List<PickableDefinition>();
        public List<TriggerDefinition> triggers = new List<TriggerDefinition>();


        public List<ItemDefinition> items = new List<ItemDefinition>();

        public ItemDefinition FindItem(string id)
        {
            return string.IsNullOrEmpty(id) ? null : items.Find(item => item != null && item.Id == id);
        }

        [NonSerialized] private Dictionary<string, HotspotDefinition> hotspotCache;
        [NonSerialized] private Dictionary<string, LevelDefinition> levelCache;

        public void InvalidateCache()
        {
            hotspotCache = null;
            levelCache = null;
        }

        public void BuildLookupCache()
        {
            hotspotCache = new Dictionary<string, HotspotDefinition>(64);
            CacheList(players);
            CacheList(enemies);
            CacheList(bosses);
            CacheList(interactables);
            CacheList(pickables);
            CacheList(triggers);

            levelCache = new Dictionary<string, LevelDefinition>(levels.Count);
            for (int i = 0; i < levels.Count; i++)
            {
                LevelDefinition lvl = levels[i];
                if (lvl != null && !string.IsNullOrEmpty(lvl.Id))
                {
                    levelCache[lvl.Id] = lvl;
                }
            }
        }

        private void CacheList<T>(List<T> list) where T : HotspotDefinition
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                T item = list[i];
                if (item != null && !string.IsNullOrEmpty(item.Id))
                {
                    hotspotCache[item.Id] = item;
                }
            }
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            InvalidateCache();
        }

        public IEnumerable<HotspotDefinition> AllHotspots()
        {
            foreach (var item in players) if (item != null) yield return item;
            foreach (var item in enemies) if (item != null) yield return item;
            foreach (var item in bosses) if (item != null) yield return item;
            foreach (var item in interactables) if (item != null) yield return item;
            foreach (var item in pickables) if (item != null) yield return item;
            foreach (var item in triggers) if (item != null) yield return item;
        }

        public HotspotDefinition FindHotspot(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (Application.isPlaying)
            {
                if (hotspotCache == null) BuildLookupCache();
                if (hotspotCache.TryGetValue(id, out HotspotDefinition cached) && cached != null)
                {
                    return cached;
                }
            }

            foreach (var item in AllHotspots()) if (item.Id == id) return item;
            return null;
        }

        public LevelDefinition FindLevel(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (Application.isPlaying)
            {
                if (levelCache == null) BuildLookupCache();
                if (levelCache.TryGetValue(id, out LevelDefinition cached) && cached != null)
                {
                    return cached;
                }
            }

            for (int i = 0; i < levels.Count; i++)
            {
                LevelDefinition item = levels[i];
                if (item != null && item.Id == id) return item;
            }
            return null;
        }
    }
}
