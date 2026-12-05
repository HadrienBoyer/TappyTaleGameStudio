using System;
using System.Collections.Generic;
using System.IO;
using TappyTale.GameEditor.Data;
using UnityEngine;

namespace TappyTale.Runtime.UI
{
    [Serializable]
    public sealed class GameSaveData
    {
        public int version = 1;
        public string savedAtUtc;
        public int levelIndex;
        public string levelId;
        public string levelName;
        public int health;
        public int coins;
        public List<string> keys = new List<string>();
    }

    /// <summary>
    /// JSON Save/Load service for GameManager and PlayerData.
    /// </summary>
    public static class GameSaveService
    {
        private const string DefaultFileName = "tappytale_save.json";

        public static string SavePath => Path.Combine(Application.persistentDataPath, DefaultFileName);

        public static bool HasSave() => File.Exists(SavePath);

        public static bool TryReadSave(out GameSaveData data)
        {
            data = null;
            if (!HasSave()) return false;
            try
            {
                string json = File.ReadAllText(SavePath);
                data = JsonUtility.FromJson<GameSaveData>(json);
                return data != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSaveService] Failed to read save file: {ex.Message}");
                return false;
            }
        }

        public static string GetSaveSummary()
        {
            if (!TryReadSave(out var data)) return "No save file";
            string level = !string.IsNullOrEmpty(data.levelName) ? data.levelName : $"Level {data.levelIndex + 1}";
            return $"Saved: {level}  ·  HP {data.health}  ·  Coins {data.coins}";
        }

        public static bool Save(GameManager manager)
        {
            if (manager == null) return false;
            try
            {
                var save = new GameSaveData
                {
                    savedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
                    levelIndex = Mathf.Max(0, manager.CurrentLevelIndex),
                    levelId = manager.CurrentLevel != null ? manager.CurrentLevel.Id : string.Empty,
                    levelName = manager.CurrentLevel != null ? manager.CurrentLevel.displayName : string.Empty
                };

                PlayerData player = manager.PlayerData;
                if (player != null)
                {
                    save.health = player.health != null ? player.health.Value : 0;
                    save.coins = player.coins != null ? player.coins.Value : 0;
                    if (player.keys != null)
                    {
                        foreach (string key in player.keys.Values)
                            save.keys.Add(key);
                    }
                }

                string dir = Path.GetDirectoryName(SavePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                File.WriteAllText(SavePath, JsonUtility.ToJson(save, true));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return false;
            }
        }

        public static bool TryLoad(GameManager manager)
        {
            if (manager == null || !TryReadSave(out var save)) return false;

            try
            {
                manager.UnloadCurrentLevel();
                manager.ResetRunState();

                if (!string.IsNullOrEmpty(save.levelId) && manager.Database != null)
                {
                    var level = manager.Database.FindLevel(save.levelId);
                    if (level != null)
                    {
                        int idx = manager.Database.levels.IndexOf(level);
                        manager.LoadLevelByIndex(idx >= 0 ? idx : save.levelIndex);
                    }
                    else
                    {
                        manager.LoadLevelByIndex(save.levelIndex);
                    }
                }
                else
                {
                    manager.LoadLevelByIndex(save.levelIndex);
                }

                PlayerData player = manager.PlayerData;
                if (player != null)
                {
                    if (player.health != null) player.health.Set(save.health);
                    if (player.coins != null) player.coins.Set(save.coins);
                    if (player.keys != null)
                    {
                        player.keys.ResetRuntime();
                        if (player.keys.Count > 0)
                        {
                            var existing = new List<string>(player.keys.Values);
                            for (int i = 0; i < existing.Count; i++)
                                player.keys.Remove(existing[i]);
                        }
                        if (save.keys != null)
                        {
                            for (int i = 0; i < save.keys.Count; i++)
                                player.keys.Add(save.keys[i]);
                        }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return false;
            }
        }

        public static void DeleteSave()
        {
            if (HasSave()) File.Delete(SavePath);
        }
    }
}
