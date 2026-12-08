#if UNITY_EDITOR
using System;
using System.IO;
using TappyTale.GameEditor.Data;
using TappyTale.LevelEditor;
using TappyTale.Runtime;
using TappyTale.Runtime.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TappyTale.GameEditor
{
    /// <summary>
    /// One-click generator for the autonomous TappyTale Prototype Kit:
    /// procedural textures, URP materials, synthesized WAV SFX, AudioCueSOs,
    /// ParticleSystem VFX prefabs, FeedbackCueSOs, stylized Hotspot prefabs,
    /// PrototypeDatabase (2 playable levels), and PrototypePlay.unity scene.
    /// </summary>
    public static class PrototypeAssetGenerator
    {
        public const string Root = GameAssetUtility.ProjectRoot + "/Prototype";
        public const string PlayScenePath = Root + "/Scenes/PrototypePlay.unity";

        private static string activeRoot = Root;
        private static string TexturesFolder => activeRoot + "/Textures";
        private static string IconsFolder => TexturesFolder + "/Icons";
        private static string MaterialsFolder => activeRoot + "/Materials";
        private static string AudioFolder => activeRoot + "/Audio";
        private static string VfxFolder => activeRoot + "/VFX";
        private static string PrefabsFolder => activeRoot + "/Prefabs";
        private static string DataFolder => activeRoot + "/Data";
        private static string AudioDataFolder => DataFolder + "/Audio";
        private static string FeedbackDataFolder => DataFolder + "/Feedback";
        private static string LevelsDataFolder => DataFolder + "/Levels";
        private static string HotspotsDataFolder => DataFolder + "/Hotspots";
        private static string ScenesFolder => activeRoot + "/Scenes";
        private static string ActivePlayScenePath => ScenesFolder + "/PrototypePlay.unity";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        [MenuItem("Tools/Tappy Tale/Generate Prototype Kit")]
        public static void GenerateFromMenu()
        {
            GameDatabase db = GenerateAll();
            if (db != null)
            {
                Selection.activeObject = db;
                EditorGUIUtility.PingObject(db);
            }
        }

        [MenuItem("Tools/Tappy Tale/Open Prototype Play Scene")]
        public static void OpenPlayScene()
        {
            string scenePath = FindExistingPlayScenePath();
            if (string.IsNullOrEmpty(scenePath))
            {
                GenerateAll();
                scenePath = PlayScenePath;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            }
        }

        private static string FindExistingPlayScenePath()
        {
            if (File.Exists(PlayScenePath)) return PlayScenePath;

            const string samplesRoot = "Assets/Samples/Tappy Tale Game Studio";
            if (Directory.Exists(samplesRoot))
            {
                string[] matches = Directory.GetFiles(samplesRoot, "PrototypePlay.unity", SearchOption.AllDirectories);
                if (matches.Length > 0)
                {
                    Array.Sort(matches, StringComparer.OrdinalIgnoreCase);
                    return matches[matches.Length - 1].Replace('\\', '/');
                }
            }

            return null;
        }

        public static GameDatabase GenerateAll() => GenerateAll(Root);

        public static GameDatabase GenerateAll(string targetRoot)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[TappyTale] Exit Play Mode before generating the Prototype Kit.");
                return null;
            }

            string normalizedRoot = string.IsNullOrWhiteSpace(targetRoot)
                ? Root
                : targetRoot.Replace('\\', '/').TrimEnd('/');
            if (!normalizedRoot.StartsWith("Assets/", StringComparison.Ordinal))
            {
                normalizedRoot = Root;
            }

            string previousRoot = activeRoot;
            activeRoot = normalizedRoot;
            try
            {
                return GenerateAllInternal();
            }
            finally
            {
                activeRoot = previousRoot;
            }
        }

        private static GameDatabase GenerateAllInternal()
        {
            EnsureAllFolders();

            // 1. Procedural Textures & Icons
            Texture2D gridTex = CreateGridTileTexture(TexturesFolder + "/Tex_GridTile.png");
            Texture2D softCircleTex = CreateSoftCircleTexture(TexturesFolder + "/Tex_SoftCircle.png");
            Texture2D sparkStarTex = CreateSparkStarTexture(TexturesFolder + "/Tex_SparkStar.png");
            Texture2D ringGlowTex = CreateRingGlowTexture(TexturesFolder + "/Tex_RingGlow.png");

            Texture2D iconPlayer = CreateIconTexture(IconsFolder + "/Icon_Player.png", new Color(0.22f, 0.68f, 1f), 0);
            Texture2D iconEnemy = CreateIconTexture(IconsFolder + "/Icon_Enemy.png", new Color(0.92f, 0.28f, 0.30f), 1);
            Texture2D iconBoss = CreateIconTexture(IconsFolder + "/Icon_Boss.png", new Color(0.74f, 0.26f, 0.90f), 2);
            Texture2D iconInteractable = CreateIconTexture(IconsFolder + "/Icon_Interactable.png", new Color(1f, 0.72f, 0.22f), 3);
            Texture2D iconPickable = CreateIconTexture(IconsFolder + "/Icon_Pickable.png", new Color(0.26f, 0.85f, 0.48f), 4);
            Texture2D iconTrigger = CreateIconTexture(IconsFolder + "/Icon_Trigger.png", new Color(0.32f, 0.88f, 0.95f), 5);

            AssetDatabase.Refresh();

            // Reload imported textures cleanly
            gridTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/Tex_GridTile.png");
            softCircleTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/Tex_SoftCircle.png");
            sparkStarTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/Tex_SparkStar.png");
            ringGlowTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/Tex_RingGlow.png");
            iconPlayer = AssetDatabase.LoadAssetAtPath<Texture2D>(IconsFolder + "/Icon_Player.png");
            iconEnemy = AssetDatabase.LoadAssetAtPath<Texture2D>(IconsFolder + "/Icon_Enemy.png");
            iconBoss = AssetDatabase.LoadAssetAtPath<Texture2D>(IconsFolder + "/Icon_Boss.png");
            iconInteractable = AssetDatabase.LoadAssetAtPath<Texture2D>(IconsFolder + "/Icon_Interactable.png");
            iconPickable = AssetDatabase.LoadAssetAtPath<Texture2D>(IconsFolder + "/Icon_Pickable.png");
            iconTrigger = AssetDatabase.LoadAssetAtPath<Texture2D>(IconsFolder + "/Icon_Trigger.png");

            // 2. URP Materials
            Material matFloor = CreateLitMaterial(MaterialsFolder + "/Mat_FloorGrid.mat", new Color(0.86f, 0.84f, 0.80f), 0.15f, 0f, Color.black, gridTex);
            Material matPlayer = CreateLitMaterial(MaterialsFolder + "/Mat_Player.mat", new Color(0.18f, 0.62f, 0.96f), 0.35f, 0.15f, new Color(0.03f, 0.10f, 0.18f));
            Material matEnemy = CreateLitMaterial(MaterialsFolder + "/Mat_Enemy.mat", new Color(0.86f, 0.22f, 0.26f), 0.30f, 0.1f, new Color(0.16f, 0.02f, 0.03f));
            Material matBoss = CreateLitMaterial(MaterialsFolder + "/Mat_Boss.mat", new Color(0.58f, 0.18f, 0.78f), 0.45f, 0.25f, new Color(0.18f, 0.04f, 0.24f));
            Material matInteractable = CreateLitMaterial(MaterialsFolder + "/Mat_Interactable.mat", new Color(0.72f, 0.44f, 0.18f), 0.25f, 0.1f, Color.black);
            Material matGold = CreateLitMaterial(MaterialsFolder + "/Mat_AccentGold.mat", new Color(1f, 0.78f, 0.20f), 0.65f, 0.7f, new Color(0.24f, 0.16f, 0.02f));
            Material matDark = CreateLitMaterial(MaterialsFolder + "/Mat_AccentDark.mat", new Color(0.14f, 0.15f, 0.19f), 0.4f, 0.2f, Color.black);
            Material matPickable = CreateLitMaterial(MaterialsFolder + "/Mat_Pickable.mat", new Color(0.22f, 0.88f, 0.48f), 0.55f, 0.2f, new Color(0.05f, 0.22f, 0.10f));
            Material matTrigger = CreateLitMaterial(MaterialsFolder + "/Mat_Trigger.mat", new Color(0.25f, 0.86f, 0.96f), 0.4f, 0.1f, new Color(0.08f, 0.30f, 0.38f));
            Material matPortal = CreateLitMaterial(MaterialsFolder + "/Mat_Portal.mat", new Color(0.82f, 0.42f, 1f), 0.5f, 0.2f, new Color(0.32f, 0.12f, 0.45f));

            Material matVfxSpark = CreateParticleMaterial(MaterialsFolder + "/Mat_VfxSpark.mat", sparkStarTex, true);
            Material matVfxRing = CreateParticleMaterial(MaterialsFolder + "/Mat_VfxRing.mat", ringGlowTex, true);
            Material matVfxSmoke = CreateParticleMaterial(MaterialsFolder + "/Mat_VfxSmoke.mat", softCircleTex, false);

            // 3. Synthesized WAV SFX + AudioCueSOs
            AudioClip sfxCoin = CreateWavClip(AudioFolder + "/SFX_Pickup_Coin.wav", 0.22f, (t, d) =>
                (Mathf.Sin(2f * Mathf.PI * (t < 0.08f ? 987.77f : 1318.51f) * t)) * Mathf.Exp(-t * 14f) * 0.55f);
            AudioClip sfxKey = CreateWavClip(AudioFolder + "/SFX_Pickup_Key.wav", 0.36f, (t, d) =>
            {
                float freq = t < 0.1f ? 880f : (t < 0.2f ? 1174.66f : 1567.98f);
                return (Mathf.Sin(2f * Mathf.PI * freq * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * freq * t)) * Mathf.Exp(-t * 7f) * 0.45f;
            });
            AudioClip sfxHealth = CreateWavClip(AudioFolder + "/SFX_Pickup_Health.wav", 0.32f, (t, d) =>
                (Mathf.Sin(2f * Mathf.PI * (440f + 440f * (t / d)) * t)) * Mathf.Sin(Mathf.PI * (t / d)) * 0.5f);
            AudioClip sfxOpen = CreateWavClip(AudioFolder + "/SFX_Interact_Open.wav", 0.35f, (t, d) =>
                (Mathf.Sin(2f * Mathf.PI * (260f + 520f * (t / d)) * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 660f * t)) * Mathf.Exp(-t * 6f) * 0.5f);
            AudioClip sfxLocked = CreateWavClip(AudioFolder + "/SFX_Interact_Locked.wav", 0.24f, (t, d) =>
            {
                float env = (t < 0.09f || (t > 0.12f && t < 0.22f)) ? 1f : 0f;
                return Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 145f * t)) * env * Mathf.Exp(-t * 8f) * 0.35f;
            });
            AudioClip sfxTrigger = CreateWavClip(AudioFolder + "/SFX_Trigger_Activate.wav", 0.28f, (t, d) =>
                Mathf.Sin(2f * Mathf.PI * (523.25f + 260f * (t / d)) * t) * Mathf.Exp(-t * 9f) * 0.45f);
            AudioClip sfxBlip = CreateWavClip(AudioFolder + "/SFX_Dialogue_Blip.wav", 0.07f, (t, d) =>
                Mathf.Sin(2f * Mathf.PI * 760f * t) * Mathf.Exp(-t * 45f) * 0.4f);
            AudioClip sfxLevelLoad = CreateWavClip(AudioFolder + "/SFX_Level_Loaded.wav", 0.45f, (t, d) =>
            {
                float f = t < 0.14f ? 392f : (t < 0.28f ? 493.88f : 587.33f);
                return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * (f * 1.5f) * t)) * Mathf.Exp(-t * 4.5f) * 0.42f;
            });
            AudioClip sfxDash = CreateWavClip(AudioFolder + "/SFX_Player_Dash.wav", 0.16f, (t, d) =>
            {
                float noise = Mathf.PerlinNoise(t * 1800f, 1.3f) * 2f - 1f;
                return (noise * 0.55f + Mathf.Sin(2f * Mathf.PI * (240f - 160f * (t / d)) * t) * 0.35f) * Mathf.Exp(-t * 16f) * 0.5f;
            });
            AudioClip sfxSlash = CreateWavClip(AudioFolder + "/SFX_Player_Slash.wav", 0.14f, (t, d) =>
            {
                float noise = Mathf.PerlinNoise(t * 2800f, 4.7f) * 2f - 1f;
                return (noise * 0.65f + Mathf.Sin(2f * Mathf.PI * (620f - 480f * (t / d)) * t) * 0.35f) * Mathf.Exp(-t * 20f) * 0.55f;
            });
            AudioClip sfxHit = CreateWavClip(AudioFolder + "/SFX_Enemy_Hit.wav", 0.15f, (t, d) =>
                (Mathf.Sin(2f * Mathf.PI * (190f - 110f * (t / d)) * t) + (Mathf.PerlinNoise(t * 2200f, 9f) * 2f - 1f) * 0.35f) * Mathf.Exp(-t * 18f) * 0.6f);
            AudioClip sfxDefeat = CreateWavClip(AudioFolder + "/SFX_Enemy_Defeated.wav", 0.38f, (t, d) =>
                (Mathf.Sin(2f * Mathf.PI * (320f - 240f * (t / d)) * t) + 0.4f * (Mathf.PerlinNoise(t * 1400f, 2f) * 2f - 1f)) * Mathf.Exp(-t * 7f) * 0.55f);

            AssetDatabase.Refresh();

            AudioCueSO cueCoin = CreateAudioCue(AudioDataFolder + "/Cue_Pickup_Coin.asset", ReloadClip(AudioFolder + "/SFX_Pickup_Coin.wav"), 0.85f, 1f, 0.95f, 1.12f);
            AudioCueSO cueKey = CreateAudioCue(AudioDataFolder + "/Cue_Pickup_Key.asset", ReloadClip(AudioFolder + "/SFX_Pickup_Key.wav"), 0.9f, 1f, 0.98f, 1.05f);
            AudioCueSO cueHealth = CreateAudioCue(AudioDataFolder + "/Cue_Pickup_Health.asset", ReloadClip(AudioFolder + "/SFX_Pickup_Health.wav"), 0.85f, 1f, 0.95f, 1.08f);
            AudioCueSO cueOpen = CreateAudioCue(AudioDataFolder + "/Cue_Interact_Open.asset", ReloadClip(AudioFolder + "/SFX_Interact_Open.wav"), 0.9f, 1f, 0.96f, 1.04f);
            AudioCueSO cueLocked = CreateAudioCue(AudioDataFolder + "/Cue_Interact_Locked.asset", ReloadClip(AudioFolder + "/SFX_Interact_Locked.wav"), 0.85f, 0.95f, 0.92f, 1.0f);
            AudioCueSO cueTrigger = CreateAudioCue(AudioDataFolder + "/Cue_Trigger_Activate.asset", ReloadClip(AudioFolder + "/SFX_Trigger_Activate.wav"), 0.85f, 1f, 0.96f, 1.06f);
            AudioCueSO cueBlip = CreateAudioCue(AudioDataFolder + "/Cue_Dialogue_Blip.asset", ReloadClip(AudioFolder + "/SFX_Dialogue_Blip.wav"), 0.65f, 0.8f, 0.94f, 1.12f);
            AudioCueSO cueLevelLoad = CreateAudioCue(AudioDataFolder + "/Cue_Level_Loaded.asset", ReloadClip(AudioFolder + "/SFX_Level_Loaded.wav"), 0.75f, 0.9f, 1f, 1f);
            AudioCueSO cueDash = CreateAudioCue(AudioDataFolder + "/Cue_Player_Dash.asset", ReloadClip(AudioFolder + "/SFX_Player_Dash.wav"), 0.75f, 0.9f, 0.92f, 1.12f);
            AudioCueSO cueSlash = CreateAudioCue(AudioDataFolder + "/Cue_Player_Slash.asset", ReloadClip(AudioFolder + "/SFX_Player_Slash.wav"), 0.8f, 0.95f, 0.92f, 1.14f);
            AudioCueSO cueHit = CreateAudioCue(AudioDataFolder + "/Cue_Enemy_Hit.asset", ReloadClip(AudioFolder + "/SFX_Enemy_Hit.wav"), 0.85f, 1f, 0.9f, 1.1f);
            AudioCueSO cueDefeat = CreateAudioCue(AudioDataFolder + "/Cue_Enemy_Defeated.asset", ReloadClip(AudioFolder + "/SFX_Enemy_Defeated.wav"), 0.9f, 1f, 0.92f, 1.06f);

            // 4. ParticleSystem Prefabs
            ParticleSystem vfxPickup = CreateBurstVfxPrefab(VfxFolder + "/VFX_PickupBurst.prefab", matVfxSpark, new Color(1f, 0.85f, 0.25f), 18, 0.45f, 4.2f, 0.35f, false);
            ParticleSystem vfxInteract = CreateBurstVfxPrefab(VfxFolder + "/VFX_InteractBurst.prefab", matVfxRing, new Color(1f, 0.75f, 0.3f), 6, 0.55f, 1.4f, 0.9f, true);
            ParticleSystem vfxTrigger = CreateBurstVfxPrefab(VfxFolder + "/VFX_TriggerPulse.prefab", matVfxRing, new Color(0.30f, 0.90f, 1f), 8, 0.60f, 1.6f, 1.1f, true);
            ParticleSystem vfxPoof = CreateBurstVfxPrefab(VfxFolder + "/VFX_SpawnPoof.prefab", matVfxSmoke, new Color(0.92f, 0.92f, 0.95f, 0.75f), 10, 0.38f, 2.2f, 0.55f, false);
            ParticleSystem vfxSlash = CreateBurstVfxPrefab(VfxFolder + "/VFX_SlashArc.prefab", matVfxSpark, new Color(0.95f, 0.98f, 1f), 12, 0.22f, 5.5f, 0.45f, false);
            ParticleSystem vfxHit = CreateBurstVfxPrefab(VfxFolder + "/VFX_HitSpark.prefab", matVfxSpark, new Color(1f, 0.32f, 0.25f), 20, 0.32f, 6.0f, 0.40f, false);

            // 5. Shared SO Channels, Variables, RuntimeSets & Feedback Palette
            LevelEventChannel levelChannel = GetOrCreateAsset<LevelEventChannel>(DataFolder + "/Prototype_LevelEventChannel.asset");
            AudioEventChannel audioChannel = GetOrCreateAsset<AudioEventChannel>(DataFolder + "/Prototype_AudioEventChannel.asset");
            FeedbackEventChannel feedbackChannel = GetOrCreateAsset<FeedbackEventChannel>(DataFolder + "/Prototype_FeedbackEventChannel.asset");
            IntVariable coinsVar = GetOrCreateAsset<IntVariable>(DataFolder + "/Prototype_Coins.asset");
            IntVariable healthVar = GetOrCreateAsset<IntVariable>(DataFolder + "/Prototype_Health.asset");
            StringSetVariable keysVar = GetOrCreateAsset<StringSetVariable>(DataFolder + "/Prototype_Keys.asset");
            PlayerData playerData = GetOrCreateAsset<PlayerData>(DataFolder + "/Prototype_PlayerData.asset");
            playerData.health = healthVar;
            playerData.coins = coinsVar;
            playerData.keys = keysVar;
            EditorUtility.SetDirty(playerData);
            HotspotRuntimeSet hotspotSet = GetOrCreateAsset<HotspotRuntimeSet>(DataFolder + "/Prototype_ActiveHotspots.asset");

            PrototypeFeedbackPaletteSO palette = GetOrCreateAsset<PrototypeFeedbackPaletteSO>(FeedbackDataFolder + "/PrototypeFeedbackPalette.asset");
            palette.onLevelLoaded = CreateFeedbackCue(FeedbackDataFolder + "/FB_LevelLoaded.asset", cueLevelLoad, vfxTrigger, false, Color.white, false, 0f, 0.1f, 0.08f);
            palette.onHotspotSpawn = CreateFeedbackCue(FeedbackDataFolder + "/FB_HotspotSpawn.asset", null, vfxPoof, false, Color.white, true, 0.18f, 0.16f, 0f);
            palette.onPickupCoin = CreateFeedbackCue(FeedbackDataFolder + "/FB_PickupCoin.asset", cueCoin, vfxPickup, true, new Color(1f, 0.85f, 0.22f), false, 0f, 0.1f, 0.05f);
            palette.onPickupKey = CreateFeedbackCue(FeedbackDataFolder + "/FB_PickupKey.asset", cueKey, vfxPickup, true, new Color(1f, 0.95f, 0.45f), false, 0f, 0.1f, 0.12f);
            palette.onPickupHealth = CreateFeedbackCue(FeedbackDataFolder + "/FB_PickupHealth.asset", cueHealth, vfxPickup, true, new Color(0.28f, 0.95f, 0.52f), false, 0f, 0.1f, 0.06f);
            palette.onInteractSuccess = CreateFeedbackCue(FeedbackDataFolder + "/FB_InteractSuccess.asset", cueOpen, vfxInteract, false, Color.white, true, 0.30f, 0.22f, 0.14f);
            palette.onInteractLocked = CreateFeedbackCue(FeedbackDataFolder + "/FB_InteractLocked.asset", cueLocked, null, false, Color.white, true, 0.16f, 0.14f, 0.08f);
            palette.onTriggerActivated = CreateFeedbackCue(FeedbackDataFolder + "/FB_TriggerActivated.asset", cueTrigger, vfxTrigger, false, Color.white, true, 0.15f, 0.18f, 0.06f);
            palette.onDialogueBlip = CreateFeedbackCue(FeedbackDataFolder + "/FB_DialogueBlip.asset", cueBlip, null, false, Color.white, false, 0f, 0.1f, 0f);
            palette.onPlayerDash = CreateFeedbackCue(FeedbackDataFolder + "/FB_PlayerDash.asset", cueDash, vfxPoof, false, Color.white, false, 0f, 0.1f, 0.05f);
            palette.onPlayerAttack = CreateFeedbackCue(FeedbackDataFolder + "/FB_PlayerAttack.asset", cueSlash, vfxSlash, false, Color.white, false, 0f, 0.1f, 0.06f);
            palette.onEnemyHit = CreateFeedbackCue(FeedbackDataFolder + "/FB_EnemyHit.asset", cueHit, vfxHit, false, Color.white, true, 0.34f, 0.16f, 0.18f);
            palette.onEnemyDefeated = CreateFeedbackCue(FeedbackDataFolder + "/FB_EnemyDefeated.asset", cueDefeat, vfxHit, true, new Color(1f, 0.55f, 0.2f), false, 0f, 0.1f, 0.28f);
            palette.onLevelToast = CreateFeedbackCue(FeedbackDataFolder + "/FB_ToastLevel.asset", cueBlip, vfxTrigger, true, new Color(1f, 0.81f, 0.38f), false, 0f, 0.1f, 0f);
            palette.onVictoryToast = CreateFeedbackCue(FeedbackDataFolder + "/FB_ToastVictory.asset", cueLevelLoad, vfxPickup, true, new Color(0.42f, 1f, 0.65f), false, 0f, 0.1f, 0f);
            palette.onDefeatToast = CreateFeedbackCue(FeedbackDataFolder + "/FB_ToastDefeat.asset", cueLocked, vfxTrigger, true, new Color(1f, 0.39f, 0.36f), false, 0f, 0.1f, 0f);
            palette.mapMarkers = GetOrCreateAsset<PrototypeMapMarkersSO>(FeedbackDataFolder + "/PrototypeMapMarkers.asset");
            palette.mapMarkers.outlineMaterial = CreateParticleMaterial(MaterialsFolder + "/Mat_MapMarker.mat", null, true);
            EditorUtility.SetDirty(palette.mapMarkers);
            EditorUtility.SetDirty(palette);

            // 6. Stylized Hotspot Prefabs
            GameObject pfPlayer = CreatePlayerPrefab(PrefabsFolder + "/PF_Player.prefab", matPlayer, matDark, matGold, hotspotSet, feedbackChannel, palette);
            GameObject pfEnemy = CreateCharacterPrefab(PrefabsFolder + "/PF_Enemy.prefab", matEnemy, matDark, 1.0f, false);
            GameObject pfBoss = CreateCharacterPrefab(PrefabsFolder + "/PF_Boss.prefab", matBoss, matGold, 1.55f, true);
            GameObject pfChest = CreateChestPrefab(PrefabsFolder + "/PF_Interactable_Chest.prefab", matInteractable, matGold);
            GameObject pfCoin = CreatePickablePrefab(PrefabsFolder + "/PF_Pickable_Coin.prefab", matGold, 0);
            GameObject pfKey = CreatePickablePrefab(PrefabsFolder + "/PF_Pickable_Key.prefab", matGold, 1);
            GameObject pfHealth = CreatePickablePrefab(PrefabsFolder + "/PF_Pickable_Health.prefab", matPickable, 2);
            GameObject pfTriggerDialogue = CreateTriggerPadPrefab(PrefabsFolder + "/PF_Trigger_Dialogue.prefab", matTrigger);
            GameObject pfTriggerPortal = CreateTriggerPadPrefab(PrefabsFolder + "/PF_Trigger_EndLevel.prefab", matPortal);

            // 7. PrototypeDatabase + Hotspots + 2 Playable Levels
            GameDatabase db = GetOrCreateAsset<GameDatabase>(DataFolder + "/PrototypeDatabase.asset");
            db.EnsureId();
            db.gameTitle = "Tappy Tale — Bleak Prototype";
            db.levels.Clear();
            db.players.Clear();
            db.enemies.Clear();
            db.bosses.Clear();
            db.interactables.Clear();
            db.pickables.Clear();
            db.triggers.Clear();

            PlayerDefinition defPlayer = GetOrCreateIdentified<PlayerDefinition>(HotspotsDataFolder + "/Proto_Player.asset");
            defPlayer.displayName = "Hero";
            defPlayer.description = "Playable diorama knight (WASD, Space Dash, LMB Slash, E Interact).";
            defPlayer.editorColor = new Color(0.22f, 0.68f, 1f);
            defPlayer.icon = iconPlayer;
            defPlayer.prefab = pfPlayer;
            defPlayer.maxHealth = 10;
            defPlayer.moveSpeed = 6.5f;
            defPlayer.attackDamage = 2;
            EditorUtility.SetDirty(defPlayer);
            db.players.Add(defPlayer);

            EnemyDefinition defEnemy = GetOrCreateIdentified<EnemyDefinition>(HotspotsDataFolder + "/Proto_Enemy.asset");
            defEnemy.displayName = "Paper Guard";
            defEnemy.description = "Melee enemy worth 3 coins.";
            defEnemy.editorColor = new Color(0.92f, 0.28f, 0.30f);
            defEnemy.icon = iconEnemy;
            defEnemy.prefab = pfEnemy;
            defEnemy.maxHealth = 4;
            defEnemy.contactDamage = 1;
            defEnemy.moveSpeed = 2.5f;
            defEnemy.rewardCoins = 3;
            EditorUtility.SetDirty(defEnemy);
            db.enemies.Add(defEnemy);

            BossDefinition defBoss = GetOrCreateIdentified<BossDefinition>(HotspotsDataFolder + "/Proto_Boss.asset");
            defBoss.displayName = "Dread Origami";
            defBoss.description = "Arena boss worth 15 coins.";
            defBoss.editorColor = new Color(0.74f, 0.26f, 0.90f);
            defBoss.icon = iconBoss;
            defBoss.prefab = pfBoss;
            defBoss.maxHealth = 12;
            defBoss.contactDamage = 2;
            defBoss.moveSpeed = 2f;
            defBoss.rewardCoins = 15;
            defBoss.phaseDescription = "Phase 1 — Guarded Stance";
            EditorUtility.SetDirty(defBoss);
            db.bosses.Add(defBoss);

            ItemDefinition courtyardKey = GetOrCreateIdentified<ItemDefinition>(DataFolder + "/CourtyardKey.asset");
            courtyardKey.displayName = "Courtyard Key";
            courtyardKey.description = "Unlocks Chest_1.";
            courtyardKey.kind = ItemKind.Key;
            EditorUtility.SetDirty(courtyardKey);
            db.items.Clear();
            db.items.Add(courtyardKey);

            InteractableDefinition defChest = GetOrCreateIdentified<InteractableDefinition>(HotspotsDataFolder + "/Proto_Chest.asset");
            defChest.displayName = "Chest_1";
            defChest.description = "Locked treasure chest. Requires Key_1.";
            defChest.editorColor = new Color(1f, 0.72f, 0.22f);
            defChest.icon = iconInteractable;
            defChest.prefab = pfChest;
            defChest.action = InteractableAction.Bonus;
            defChest.requiredKey = courtyardKey;
            defChest.requiredKeyId = "Key_1";
            defChest.eventKey = "Open_Chest_1";
            defChest.oneShot = true;
            EditorUtility.SetDirty(defChest);
            db.interactables.Add(defChest);

            PickableDefinition defCoin = GetOrCreateIdentified<PickableDefinition>(HotspotsDataFolder + "/Proto_Coin.asset");
            defCoin.displayName = "Gold Coin";
            defCoin.description = "Adds +1 coin.";
            defCoin.editorColor = new Color(1f, 0.85f, 0.25f);
            defCoin.icon = iconPickable;
            defCoin.prefab = pfCoin;
            defCoin.action = PickableAction.Coins;
            defCoin.amount = 1;
            defCoin.itemKey = "Gold_Coin";
            EditorUtility.SetDirty(defCoin);
            db.pickables.Add(defCoin);

            PickableDefinition defKey = GetOrCreateIdentified<PickableDefinition>(HotspotsDataFolder + "/Proto_Key_1.asset");
            defKey.displayName = "Key_1";
            defKey.description = "Unlocks Chest_1.";
            defKey.editorColor = new Color(0.95f, 0.90f, 0.30f);
            defKey.icon = iconPickable;
            defKey.prefab = pfKey;
            defKey.action = PickableAction.Key;
            defKey.amount = 1;
            defKey.item = courtyardKey;
            defKey.itemKey = "Key_1";
            EditorUtility.SetDirty(defKey);
            db.pickables.Add(defKey);

            PickableDefinition defHealth = GetOrCreateIdentified<PickableDefinition>(HotspotsDataFolder + "/Proto_Health.asset");
            defHealth.displayName = "Vital Crystal";
            defHealth.description = "Restores +2 HP.";
            defHealth.editorColor = new Color(0.26f, 0.85f, 0.48f);
            defHealth.icon = iconPickable;
            defHealth.prefab = pfHealth;
            defHealth.action = PickableAction.Health;
            defHealth.amount = 2;
            defHealth.itemKey = "Health_Crystal";
            EditorUtility.SetDirty(defHealth);
            db.pickables.Add(defHealth);

            TriggerDefinition defDialogue = GetOrCreateIdentified<TriggerDefinition>(HotspotsDataFolder + "/Proto_Trigger_Dialogue.asset");
            defDialogue.displayName = "Intro Rune";
            defDialogue.description = "Shows a multi-line prototype tutorial dialogue.";
            defDialogue.editorColor = new Color(0.32f, 0.88f, 0.95f);
            defDialogue.icon = iconTrigger;
            defDialogue.prefab = pfTriggerDialogue;
            defDialogue.action = TriggerAction.Dialogue;
            defDialogue.dialogue = "Welcome, {playerName}! Find Key_1 to unlock the Golden Chest.\nUse SPACE to Dash and LEFT CLICK to slash Paper Guards.\nStep on the violet portal to enter the Boss Arena!";
            defDialogue.eventKey = "Intro_Dialogue";
            defDialogue.oneShot = true;
            EditorUtility.SetDirty(defDialogue);
            db.triggers.Add(defDialogue);

            LevelDefinition level1 = GetOrCreateIdentified<LevelDefinition>(LevelsDataFolder + "/Proto_Level_01.asset");
            LevelDefinition level2 = GetOrCreateIdentified<LevelDefinition>(LevelsDataFolder + "/Proto_Level_02.asset");

            TriggerDefinition defEndLevel = GetOrCreateIdentified<TriggerDefinition>(HotspotsDataFolder + "/Proto_Trigger_EndLevel.asset");
            defEndLevel.displayName = "Arena Portal";
            defEndLevel.description = "Loads the next level.";
            defEndLevel.editorColor = new Color(0.82f, 0.42f, 1f);
            defEndLevel.icon = iconTrigger;
            defEndLevel.prefab = pfTriggerPortal;
            defEndLevel.action = TriggerAction.EndLevel;
            defEndLevel.eventKey = "Level_Exit";
            defEndLevel.nextLevelId = "";
            defEndLevel.oneShot = true;
            EditorUtility.SetDirty(defEndLevel);
            db.triggers.Add(defEndLevel);

            // Populate Level 01 (8x8, cellSize 2.5)
            level1.displayName = "01 · Paper Courtyard";
            level1.description = "Find Key_1, unlock Chest_1, defeat the guards, and step on the portal.";
            level1.columns = 8;
            level1.rows = 8;
            level1.cellSize = 2.5f;
            level1.origin = Vector3.zero;
            level1.placements.Clear();
            level1.placements.Add(new HotspotPlacement { definitionId = defPlayer.Id, x = 1, y = 1 });
            level1.placements.Add(new HotspotPlacement { definitionId = defDialogue.Id, x = 2, y = 1 });
            level1.placements.Add(new HotspotPlacement { definitionId = defCoin.Id, x = 3, y = 2 });
            level1.placements.Add(new HotspotPlacement { definitionId = defCoin.Id, x = 4, y = 2 });
            level1.placements.Add(new HotspotPlacement { definitionId = defKey.Id, x = 1, y = 6 });
            level1.placements.Add(new HotspotPlacement { definitionId = defChest.Id, x = 5, y = 5 });
            level1.placements.Add(new HotspotPlacement { definitionId = defHealth.Id, x = 6, y = 1 });
            level1.placements.Add(new HotspotPlacement { definitionId = defEnemy.Id, x = 4, y = 4 });
            level1.placements.Add(new HotspotPlacement { definitionId = defEnemy.Id, x = 5, y = 3 });
            level1.placements.Add(new HotspotPlacement { definitionId = defEndLevel.Id, x = 6, y = 6 });
            EditorUtility.SetDirty(level1);
            db.levels.Add(level1);

            // Populate Level 02 (8x8, cellSize 2.5)
            level2.displayName = "02 · Dread Arena";
            level2.description = "Defeat Dread Origami and claim the arena coins.";
            level2.columns = 8;
            level2.rows = 8;
            level2.cellSize = 2.5f;
            level2.origin = Vector3.zero;
            level2.placements.Clear();
            level2.placements.Add(new HotspotPlacement { definitionId = defPlayer.Id, x = 1, y = 4 });
            level2.placements.Add(new HotspotPlacement { definitionId = defBoss.Id, x = 5, y = 4 });
            level2.placements.Add(new HotspotPlacement { definitionId = defHealth.Id, x = 2, y = 1 });
            level2.placements.Add(new HotspotPlacement { definitionId = defCoin.Id, x = 6, y = 2 });
            level2.placements.Add(new HotspotPlacement { definitionId = defCoin.Id, x = 6, y = 6 });
            level2.placements.Add(new HotspotPlacement { definitionId = defEndLevel.Id, x = 7, y = 4 });
            EditorUtility.SetDirty(level2);
            db.levels.Add(level2);

            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();

            // 8. Build Playable Prototype Scene
            BuildPrototypeScene(db, levelChannel, audioChannel, feedbackChannel, palette, playerData, hotspotSet, matFloor);

            Debug.Log("[TappyTale] Prototype Kit generated successfully at " + activeRoot + ". Open " + ActivePlayScenePath + " and press Play!", db);
            return db;
        }

        public static void LinkPrototypeAssetsToDatabase(GameDatabase database)
        {
            if (database == null) return;

            GameObject pfPlayer = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PF_Player.prefab");
            if (pfPlayer == null)
            {
                GenerateAll();
                pfPlayer = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PF_Player.prefab");
            }

            GameObject pfEnemy = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PF_Enemy.prefab");
            GameObject pfBoss = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PF_Boss.prefab");
            GameObject pfChest = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PF_Interactable_Chest.prefab");
            GameObject pfCoin = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PF_Pickable_Coin.prefab");
            GameObject pfKey = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PF_Pickable_Key.prefab");
            GameObject pfHealth = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PF_Pickable_Health.prefab");
            GameObject pfTrigger = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PF_Trigger_Dialogue.prefab");
            GameObject pfPortal = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PF_Trigger_EndLevel.prefab");

            int updated = 0;
            foreach (HotspotDefinition def in database.AllHotspots())
            {
                if (def == null) continue;
                bool changed = false;

                if (def.prefab == null)
                {
                    Undo.RecordObject(def, "Link Prototype Prefab");
                    switch (def)
                    {
                        case PlayerDefinition _: def.prefab = pfPlayer; break;
                        case EnemyDefinition _: def.prefab = pfEnemy; break;
                        case BossDefinition _: def.prefab = pfBoss; break;
                        case InteractableDefinition _: def.prefab = pfChest; break;
                        case PickableDefinition p:
                            def.prefab = p.action == PickableAction.Key ? pfKey : (p.action == PickableAction.Health ? pfHealth : pfCoin);
                            break;
                        case TriggerDefinition t:
                            def.prefab = t.action == TriggerAction.EndLevel ? pfPortal : pfTrigger;
                            break;
                    }
                    changed = def.prefab != null;
                }

                if (def.icon == null)
                {
                    Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconsFolder}/Icon_{def.Kind}.png");
                    if (icon != null)
                    {
                        Undo.RecordObject(def, "Link Prototype Icon");
                        def.icon = icon;
                        changed = true;
                    }
                }

                if (changed)
                {
                    EditorUtility.SetDirty(def);
                    updated++;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[TappyTale] Linked prototype prefabs/icons to {updated} hotspot(s) in '{database.name}'.", database);
        }

        private static void BuildPrototypeScene(
            GameDatabase db,
            LevelEventChannel levelChannel,
            AudioEventChannel audioChannel,
            FeedbackEventChannel feedbackChannel,
            PrototypeFeedbackPaletteSO palette,
            PlayerData playerData,
            HotspotRuntimeSet hotspotSet,
            Material floorMat)
        {
            Scene previousScene = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);

            // Directional Light (crisp Bleak diorama angle)
            var lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1f, 0.96f, 0.90f);
            dirLight.intensity = 1.25f;
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            // Main Camera with Isometric Follow + Shake
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera cam = camGo.AddComponent<Camera>();
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.10f, 0.14f, 1f);
            cam.fieldOfView = 36f;
            camGo.AddComponent<AudioListener>();
            PrototypeCameraFollow camFollow = camGo.AddComponent<PrototypeCameraFollow>();
            camFollow.ConfigureReferences(hotspotSet, feedbackChannel);
            camGo.transform.position = new Vector3(-6f, 13.5f, -6f);
            camGo.transform.LookAt(new Vector3(5f, 0f, 5f));

            // Central GameManager
            var gmGo = new GameObject("GameManager");
            GameManager gm = gmGo.AddComponent<GameManager>();
            gm.EnableLevelStreaming(true);
            gm.ConfigureReferences(db, levelChannel, audioChannel, feedbackChannel, palette, playerData, hotspotSet, floorMat);

            // Audio & Feedback Pools
            var audioGo = new GameObject("AudioPoolPlayer");
            AudioPoolPlayer audioPool = audioGo.AddComponent<AudioPoolPlayer>();
            audioPool.SetChannel(audioChannel);

            var feedbackGo = new GameObject("FeedbackPoolPlayer");
            FeedbackPoolPlayer feedbackPool = feedbackGo.AddComponent<FeedbackPoolPlayer>();
            feedbackPool.SetChannels(feedbackChannel, audioChannel);

            // Event-driven HUD
            var hudGo = new GameObject("PrototypeHUD");
            PrototypeHudController hud = hudGo.AddComponent<PrototypeHudController>();
            hud.ConfigureReferences(levelChannel, feedbackChannel, palette, gm);

            EditorSceneManager.SaveScene(scene, ActivePlayScenePath);
            EditorSceneManager.CloseScene(scene, true);
            if (previousScene.IsValid() && previousScene.isLoaded)
            {
                SceneManager.SetActiveScene(previousScene);
            }
        }

        // --- Prefab Builders ---

        private static GameObject CreatePlayerPrefab(string path, Material bodyMat, Material darkMat, Material goldMat, HotspotRuntimeSet set, FeedbackEventChannel feedback, PrototypeFeedbackPaletteSO palette)
        {
            var root = new GameObject("PF_Player") { tag = "Player" };
            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.6f;
            cc.radius = 0.42f;
            cc.center = new Vector3(0f, 0.8f, 0f);

            GameObject body = CreatePrimitiveChild(root.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.85f, 0f), new Vector3(0.75f, 0.8f, 0.75f), bodyMat, false);
            CreatePrimitiveChild(body.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 0.35f, 0.42f), new Vector3(0.62f, 0.22f, 0.28f), darkMat, false);
            CreatePrimitiveChild(root.transform, "Sword", PrimitiveType.Cube, new Vector3(0.52f, 0.78f, 0.32f), new Vector3(0.10f, 0.14f, 0.95f), goldMat, false);

            root.AddComponent<HotspotRuntimeBinding>();
            root.AddComponent<TransformPunch>();
            PrototypePlayerController ctrl = root.AddComponent<PrototypePlayerController>();
            ctrl.ConfigureReferences(set, feedback, palette);

            return SaveAndDestroy(root, path);
        }

        private static GameObject CreateCharacterPrefab(string path, Material bodyMat, Material accentMat, float scale, bool isBoss)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.height = 1.6f * scale;
            col.radius = 0.48f * scale;
            col.center = new Vector3(0f, 0.8f * scale, 0f);

            GameObject body = CreatePrimitiveChild(root.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.85f * scale, 0f), new Vector3(0.8f, 0.85f, 0.8f) * scale, bodyMat, false);
            CreatePrimitiveChild(body.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 0.32f, 0.42f), new Vector3(0.65f, 0.2f, 0.25f), accentMat, false);
            if (isBoss)
            {
                CreatePrimitiveChild(body.transform, "Crown", PrimitiveType.Cylinder, new Vector3(0f, 0.95f, 0f), new Vector3(0.7f, 0.2f, 0.7f), accentMat, false);
            }

            root.AddComponent<HotspotRuntimeBinding>();
            root.AddComponent<TransformPunch>();
            return SaveAndDestroy(root, path);
        }

        private static GameObject CreateChestPrefab(string path, Material woodMat, Material goldMat)
        {
            var root = new GameObject("PF_Interactable_Chest");
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(1.1f, 0.85f, 0.85f);
            col.center = new Vector3(0f, 0.42f, 0f);

            CreatePrimitiveChild(root.transform, "Base", PrimitiveType.Cube, new Vector3(0f, 0.32f, 0f), new Vector3(1.05f, 0.62f, 0.78f), woodMat, false);
            CreatePrimitiveChild(root.transform, "Lid", PrimitiveType.Cube, new Vector3(0f, 0.68f, 0f), new Vector3(1.10f, 0.20f, 0.82f), goldMat, false);
            CreatePrimitiveChild(root.transform, "Lock", PrimitiveType.Cube, new Vector3(0f, 0.56f, 0.41f), new Vector3(0.22f, 0.24f, 0.12f), goldMat, false);

            root.AddComponent<HotspotRuntimeBinding>();
            root.AddComponent<TransformPunch>();
            return SaveAndDestroy(root, path);
        }

        private static GameObject CreatePickablePrefab(string path, Material mat, int shapeKind)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            if (shapeKind == 0) // Coin
            {
                CreatePrimitiveChild(root.transform, "Coin", PrimitiveType.Cylinder, new Vector3(0f, 0.75f, 0f), new Vector3(0.55f, 0.08f, 0.55f), mat, false)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            else if (shapeKind == 1) // Key
            {
                CreatePrimitiveChild(root.transform, "KeyHead", PrimitiveType.Sphere, new Vector3(0f, 1.05f, 0f), new Vector3(0.38f, 0.38f, 0.22f), mat, false);
                CreatePrimitiveChild(root.transform, "KeyShaft", PrimitiveType.Cube, new Vector3(0f, 0.65f, 0f), new Vector3(0.14f, 0.55f, 0.14f), mat, false);
                CreatePrimitiveChild(root.transform, "KeyTooth", PrimitiveType.Cube, new Vector3(0.15f, 0.48f, 0f), new Vector3(0.22f, 0.12f, 0.12f), mat, false);
            }
            else // Health Crystal
            {
                GameObject crystal = CreatePrimitiveChild(root.transform, "Crystal", PrimitiveType.Cube, new Vector3(0f, 0.8f, 0f), new Vector3(0.42f, 0.65f, 0.42f), mat, false);
                crystal.transform.localRotation = Quaternion.Euler(35f, 45f, 0f);
            }

            root.AddComponent<HotspotRuntimeBinding>();
            root.AddComponent<TransformPunch>();
            return SaveAndDestroy(root, path);
        }

        private static GameObject CreateTriggerPadPrefab(string path, Material mat)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            CreatePrimitiveChild(root.transform, "Pad", PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(1.6f, 0.05f, 1.6f), mat, false);
            root.AddComponent<HotspotRuntimeBinding>();
            return SaveAndDestroy(root, path);
        }

        private static ParticleSystem CreateBurstVfxPrefab(string path, Material mat, Color color, int burstCount, float lifetime, float speed, float size, bool horizontalRing)
        {
            var go = new GameObject(Path.GetFileNameWithoutExtension(path));
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = lifetime;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.None;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = horizontalRing ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere;
            shape.radius = horizontalRing ? 0.35f : 0.25f;
            if (horizontalRing) shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve curve = horizontalRing
                ? AnimationCurve.EaseInOut(0f, 0.2f, 1f, 1.6f)
                : AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (horizontalRing) renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;

            GameObject saved = SaveAndDestroy(go, path);
            return saved.GetComponent<ParticleSystem>();
        }

        // --- Procedural Asset Helpers ---

        private static GameObject CreatePrimitiveChild(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider)
        {
            GameObject child = GameObject.CreatePrimitive(type);
            child.name = name;
            child.transform.SetParent(parent, false);
            child.transform.localPosition = localPos;
            child.transform.localScale = localScale;
            if (!keepCollider)
            {
                Collider col = child.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            MeshRenderer mr = child.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            return child;
        }

        private static GameObject SaveAndDestroy(GameObject temp, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
            UnityEngine.Object.DestroyImmediate(temp);
            return prefab;
        }

        private static Material CreateLitMaterial(string path, Color baseColor, float smoothness, float metallic, Color emission, Texture2D mainTex = null)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, baseColor);
            mat.color = baseColor;
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, smoothness);
            if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, metallic);
            if (mainTex != null && mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, mainTex);

            if (emission.maxColorComponent > 0.001f && mat.HasProperty(EmissionColorId))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, emission);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateParticleMaterial(string path, Texture2D tex, bool additive)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (tex != null && mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, tex);
            if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f); // Transparent
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, additive ? 2f : 0f); // Additive or Alpha
            if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, 0f);
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D CreateGridTileTexture(string path)
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int border = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                    float paperGrain = (Mathf.PerlinNoise(x * 0.09f, y * 0.09f) - 0.5f) * 0.06f;
                    Color c;
                    if (border < 5)
                    {
                        c = new Color(0.18f, 0.20f, 0.24f, 1f);
                    }
                    else if (border < 11)
                    {
                        c = new Color(0.32f, 0.35f, 0.40f, 1f);
                    }
                    else
                    {
                        float shade = 0.26f + paperGrain;
                        c = new Color(shade, shade + 0.01f, shade + 0.04f, 1f);
                    }
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return null;
        }

        private static Texture2D CreateSoftCircleTexture(string path)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - dist);
                    a = a * a;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return null;
        }

        private static Texture2D CreateSparkStarTexture(string path)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x - half) / half);
                    float dy = Mathf.Abs((y - half) / half);
                    float star = Mathf.Clamp01(1f - (Mathf.Pow(dx, 0.55f) + Mathf.Pow(dy, 0.55f)));
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2.2f);
                    float a = Mathf.Clamp01(star * 1.3f + core * 0.6f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return null;
        }

        private static Texture2D CreateRingGlowTexture(string path)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.72f) / 0.16f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, ring * ring);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return null;
        }

        private static Texture2D CreateIconTexture(string path, Color accent, int shape)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool inside;
                    switch (shape)
                    {
                        case 0: inside = r < 0.72f; break; // Player circle
                        case 1: inside = Mathf.Abs(dx) + Mathf.Abs(dy) < 0.85f; break; // Enemy diamond
                        case 2: inside = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) < 0.75f && (dy > -0.2f || Mathf.Abs(dx) < 0.5f); break; // Boss crown
                        case 3: inside = Mathf.Abs(dx) < 0.68f && Mathf.Abs(dy) < 0.52f; break; // Chest rect
                        case 4: inside = (Mathf.Pow(Mathf.Abs(dx), 0.7f) + Mathf.Pow(Mathf.Abs(dy), 0.7f)) < 0.88f; break; // Pickable star
                        default: inside = r < 0.78f && r > 0.45f; break; // Trigger ring
                    }
                    pixels[y * size + x] = inside ? accent : new Color(0f, 0f, 0f, 0f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return null;
        }

        private static AudioClip CreateWavClip(string path, float durationSeconds, Func<float, float, float> sampleFunc)
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * durationSeconds));
            byte[] pcm = new byte[sampleCount * 2];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float sample = Mathf.Clamp(sampleFunc(t, durationSeconds), -1f, 1f);
                short s = (short)Mathf.RoundToInt(sample * 32767f);
                pcm[i * 2] = (byte)(s & 0xFF);
                pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
            }

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + pcm.Length);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)1); // Mono
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(pcm.Length);
                bw.Write(pcm);
            }
            return null;
        }

        private static AudioClip ReloadClip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        private static AudioCueSO CreateAudioCue(string path, AudioClip clip, float minVol, float maxVol, float minPitch, float maxPitch)
        {
            AudioCueSO cue = GetOrCreateAsset<AudioCueSO>(path);
            cue.clips = clip != null ? new[] { clip } : Array.Empty<AudioClip>();
            cue.volumeRange = new Vector2(minVol, maxVol);
            cue.pitchRange = new Vector2(minPitch, maxPitch);
            cue.spatialBlend = 0.2f;
            EditorUtility.SetDirty(cue);
            return cue;
        }

        private static FeedbackCueSO CreateFeedbackCue(string path, AudioCueSO audio, ParticleSystem vfx, bool overrideColor, Color color, bool punch, float strength, float duration, float shake)
        {
            FeedbackCueSO cue = GetOrCreateAsset<FeedbackCueSO>(path);
            cue.audioCue = audio;
            cue.particlePrefab = vfx;
            cue.overrideParticleColor = overrideColor;
            cue.particleColor = color;
            cue.punchTargetScale = punch;
            cue.punchStrength = strength;
            cue.punchDuration = duration;
            cue.cameraShakeIntensity = shake;
            EditorUtility.SetDirty(cue);
            return cue;
        }

        private static T GetOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static T GetOrCreateIdentified<T>(string path) where T : IdentifiedAsset
        {
            T asset = GetOrCreateAsset<T>(path);
            asset.EnsureId();
            return asset;
        }

        private static void EnsureAllFolders()
        {
            EnsureFolder(activeRoot);
            EnsureFolder(TexturesFolder);
            EnsureFolder(IconsFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(AudioFolder);
            EnsureFolder(VfxFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(DataFolder);
            EnsureFolder(AudioDataFolder);
            EnsureFolder(FeedbackDataFolder);
            EnsureFolder(LevelsDataFolder);
            EnsureFolder(HotspotsDataFolder);
            EnsureFolder(ScenesFolder);
        }

        private static void EnsureFolder(string path)
        {
            string current = "Assets";
            string[] segments = path.Split('/');
            for (int i = 1; i < segments.Length; i++)
            {
                string next = current + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }
                current = next;
            }
        }
    }

    internal sealed class PrototypeSampleAutoBuilder : AssetPostprocessor
    {
        private static readonly System.Collections.Generic.HashSet<string> PendingRoots =
            new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool scheduled;

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (importedAssets == null || importedAssets.Length == 0) return;

            foreach (string assetPath in importedAssets)
            {
                if (!TryGetImportedSampleRoot(assetPath, out string sampleRoot)) continue;

                string scenePath = sampleRoot + "/Scenes/PrototypePlay.unity";
                bool isTargetedSampleImport = importedAssets.Length <= 4;
                if (!File.Exists(scenePath) || isTargetedSampleImport)
                {
                    PendingRoots.Add(sampleRoot);
                }
            }

            if (PendingRoots.Count > 0 && !scheduled)
            {
                scheduled = true;
                EditorApplication.delayCall += ProcessPendingSamples;
            }
        }

        private static void ProcessPendingSamples()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += ProcessPendingSamples;
                return;
            }

            scheduled = false;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                PendingRoots.Clear();
                return;
            }

            string[] roots = new string[PendingRoots.Count];
            PendingRoots.CopyTo(roots);
            PendingRoots.Clear();

            for (int i = 0; i < roots.Length; i++)
            {
                string sampleRoot = roots[i];
                if (!Directory.Exists(sampleRoot)) continue;
                GameDatabase db = PrototypeAssetGenerator.GenerateAll(sampleRoot);
                if (db != null)
                {
                    EditorGUIUtility.PingObject(db);
                }
            }
        }

        private static bool TryGetImportedSampleRoot(string assetPath, out string sampleRoot)
        {
            sampleRoot = null;
            if (string.IsNullOrEmpty(assetPath)) return false;
            string normalized = assetPath.Replace('\\', '/');
            const string prefix = "Assets/Samples/Tappy Tale Game Studio/";
            const string suffix = "/Prototype/README.md";
            if (!normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                !normalized.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            sampleRoot = normalized.Substring(0, normalized.Length - "/README.md".Length);
            return true;
        }
    }
}
#endif
