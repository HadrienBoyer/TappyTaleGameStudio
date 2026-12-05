using System;
using UnityEngine;

namespace TappyTale.Runtime.UI
{
    [Serializable]
    public sealed class GameSettingsData
    {
        // Audio (0..1)
        public float masterVolume = 1f;
        public float musicVolume = 0.8f;
        public float sfxVolume = 1f;
        public float uiVolume = 1f;
        public float ambienceVolume = 0.9f;

        // Controls
        public float mouseSensitivity = 1f;
        public bool invertY;
        public bool cameraShake = true;

        // Graphics & Post-Processing
        public bool postProcessing = true;
        public bool bloom = true;
        public bool vignette = true;
        public int qualityLevel = -1;
        public bool fullscreen = true;
        public bool vsync = true;
    }

    /// <summary>
    /// Persistent runtime settings store (PlayerPrefs JSON) accessible from both Main Menu and Gameplay.
    /// </summary>
    public static class GameSettings
    {
        private const string PrefsKey = "TappyTale.GameSettings.v1";

        private static GameSettingsData current;

        public static event Action<GameSettingsData> Changed;

        public static GameSettingsData Current
        {
            get
            {
                if (current == null) Load();
                return current;
            }
        }

        public static float MouseSensitivity => Current.mouseSensitivity;
        public static bool InvertY => Current.invertY;
        public static bool CameraShake => Current.cameraShake;
        public static float SfxVolume => Current.sfxVolume;

        public static void Load()
        {
            if (PlayerPrefs.HasKey(PrefsKey))
            {
                string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
                if (!string.IsNullOrEmpty(json))
                {
                    try
                    {
                        current = JsonUtility.FromJson<GameSettingsData>(json);
                    }
                    catch
                    {
                        current = null;
                    }
                }
            }

            if (current == null)
            {
                current = CreateDefaults();
            }

            Clamp(current);
        }

        public static void Save()
        {
            if (current == null) current = CreateDefaults();
            Clamp(current);
            PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(current));
            PlayerPrefs.Save();
            Changed?.Invoke(current);
        }

        public static void ResetToDefaults()
        {
            current = CreateDefaults();
            Save();
        }

        public static float LinearToDecibels(float linear)
        {
            return linear <= 0.0001f ? -80f : Mathf.Log10(Mathf.Clamp01(linear)) * 20f;
        }

        private static GameSettingsData CreateDefaults()
        {
            return new GameSettingsData
            {
                masterVolume = 1f,
                musicVolume = 0.8f,
                sfxVolume = 1f,
                uiVolume = 1f,
                ambienceVolume = 0.9f,
                mouseSensitivity = 1f,
                invertY = false,
                cameraShake = true,
                postProcessing = true,
                bloom = true,
                vignette = true,
                qualityLevel = QualitySettings.GetQualityLevel(),
                fullscreen = Screen.fullScreen,
                vsync = QualitySettings.vSyncCount > 0
            };
        }

        private static void Clamp(GameSettingsData data)
        {
            data.masterVolume = Mathf.Clamp01(data.masterVolume);
            data.musicVolume = Mathf.Clamp01(data.musicVolume);
            data.sfxVolume = Mathf.Clamp01(data.sfxVolume);
            data.uiVolume = Mathf.Clamp01(data.uiVolume);
            data.ambienceVolume = Mathf.Clamp01(data.ambienceVolume);
            data.mouseSensitivity = Mathf.Clamp(data.mouseSensitivity, 0.1f, 5f);
            int maxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
            if (data.qualityLevel < 0 || data.qualityLevel > maxQuality)
                data.qualityLevel = QualitySettings.GetQualityLevel();
        }
    }
}
