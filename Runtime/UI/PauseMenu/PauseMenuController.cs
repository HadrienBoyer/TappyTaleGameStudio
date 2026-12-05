using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace TappyTale.Runtime.UI
{
    public enum PauseMenuMode
    {
        InGame,
        MainMenu
    }

    /// <summary>
    /// 100% UI Toolkit Pause & Settings panel usable both in-game (Pause Menu) and in Main Menu (Settings / Load / Quit).
    /// Supports AudioMixer + direct AudioSource groups, Mouse Sensitivity, URP Post-Processing (Volume/Bloom/Vignette),
    /// Quality/Display settings, and JSON Save/Load.
    /// </summary>
    public sealed class PauseMenuController : MonoBehaviour
    {
        [Header("Mode & Scene Flow")]
        [SerializeField] private PauseMenuMode mode = PauseMenuMode.InGame;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private string gameplayScenePath;
        [SerializeField] private string mainMenuScenePath;
        [SerializeField] private SceneFlowSettings sceneFlow = new SceneFlowSettings();
        [SerializeField] private bool pauseTimeScaleInGame = true;
        [SerializeField] private int sortingOrder = 100;

        [Header("UI Toolkit (Optional — auto-created if unassigned)")]
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private VisualTreeAsset menuTemplate;

        [Header("Audio Mixer (Optional)")]
        [SerializeField] private AudioMixer audioMixer;
        [SerializeField] private string masterVolumeParam = "MasterVolume";
        [SerializeField] private string musicVolumeParam = "MusicVolume";
        [SerializeField] private string sfxVolumeParam = "SfxVolume";
        [SerializeField] private string uiVolumeParam = "UiVolume";
        [SerializeField] private string ambienceVolumeParam = "AmbienceVolume";

        [Header("Direct Audio Sources (Optional fallback when no AudioMixer is used)")]
        [SerializeField] private AudioSource[] musicSources;
        [SerializeField] private AudioSource[] sfxSources;
        [SerializeField] private AudioSource[] uiSources;
        [SerializeField] private AudioSource[] ambienceSources;

        [Header("Post-Processing (Optional — auto-finds Global Volume & Main Camera if unassigned)")]
        [SerializeField] private Volume postProcessVolume;
        [SerializeField] private Camera targetCamera;

        public event Action Paused;
        public event Action Resumed;
        public event Action GameSaved;
        public event Action GameLoaded;
        public event Action ReturnToMainMenuRequested;
        public event Action QuitRequested;

        public bool IsOpen { get; private set; }
        public PauseMenuMode Mode => mode;

        private OverlayUI.OverlayHandle ownedOverlay;
        private VisualElement backdrop;
        private Label menuKicker;
        private Label menuTitle;
        private Button resumeButton;
        private Button saveButton;
        private Button loadButton;
        private Label saveMetaLabel;
        private Button mainMenuButton;
        private Button quitButton;
        private Button closeButton;
        private Button resetDefaultsButton;
        private Label statusLabel;

        // Tabs
        private Button tabAudio;
        private Button tabControls;
        private Button tabGraphics;
        private VisualElement panelAudio;
        private VisualElement panelControls;
        private VisualElement panelGraphics;

        // Audio controls
        private Slider masterSlider;
        private Label masterValue;
        private Slider musicSlider;
        private Label musicValue;
        private Slider sfxSlider;
        private Label sfxValue;
        private Slider uiSlider;
        private Label uiValue;
        private Slider ambienceSlider;
        private Label ambienceValue;

        // Controls
        private Slider sensitivitySlider;
        private Label sensitivityValue;
        private Toggle invertYToggle;
        private Toggle cameraShakeToggle;

        // Graphics
        private Toggle postProcessToggle;
        private Toggle bloomToggle;
        private Toggle vignetteToggle;
        private DropdownField qualityDropdown;
        private Toggle fullscreenToggle;
        private Toggle vsyncToggle;

        private InputAction togglePauseAction;
        private float previousTimeScale = 1f;
        private bool timeScalePaused;

        private void Awake()
        {
            if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
            BuildUi();
            SetupInput();
            GameSettings.Load();
            SyncControlsFromSettings();
            ApplyAllSettings();
            ApplyModeLayout();
            SetOpen(false, notify: false);
        }

        private void OnEnable()
        {
            togglePauseAction?.Enable();
        }

        private void OnDisable()
        {
            togglePauseAction?.Disable();
            RestoreTimeScale();
        }

        private void OnDestroy()
        {
            if (togglePauseAction != null)
            {
                togglePauseAction.performed -= HandleTogglePauseInput;
                togglePauseAction.Dispose();
                togglePauseAction = null;
            }
            RestoreTimeScale();
            ownedOverlay?.Dispose();
            ownedOverlay = null;
        }

        public void SetMode(PauseMenuMode newMode)
        {
            mode = newMode;
            ApplyModeLayout();
        }

        public void Open()
        {
            if (SceneFlow.IsLoading) return;
            SetOpen(true, notify: true);
        }

        public void OpenMainMenuSettings()
        {
            SetMode(PauseMenuMode.MainMenu);
            Open();
        }

        public void OpenPause()
        {
            SetMode(PauseMenuMode.InGame);
            Open();
        }

        public void Close()
        {
            SetOpen(false, notify: true);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        private void SetupInput()
        {
            togglePauseAction = new InputAction("TogglePause", InputActionType.Button);
            togglePauseAction.AddBinding("<Keyboard>/escape");
            togglePauseAction.AddBinding("<Gamepad>/start");
            togglePauseAction.performed += HandleTogglePauseInput;
        }

        private void HandleTogglePauseInput(InputAction.CallbackContext _)
        {
            if (SceneFlow.IsLoading) return;
            if (mode == PauseMenuMode.MainMenu)
            {
                if (IsOpen) Close();
                return;
            }
            Toggle();
        }

        private void BuildUi()
        {
            VisualElement root;
            if (uiDocument != null)
            {
                root = uiDocument.rootVisualElement;
            }
            else
            {
                ownedOverlay = OverlayUI.CreateDocument(transform, "PauseMenu_UITK", sortingOrder, blockInput: false);
                root = ownedOverlay.Root;
            }

            if (menuTemplate == null)
                menuTemplate = Resources.Load<VisualTreeAsset>("UI/PauseMenu/PauseMenu");

            if (menuTemplate != null && root.Q<VisualElement>("pauseBackdrop") == null)
            {
                menuTemplate.CloneTree(root);
            }

            backdrop = root.Q<VisualElement>("pauseBackdrop");
            if (backdrop == null)
            {
                Debug.LogError("[PauseMenuController] PauseMenu.uxml could not be loaded (missing 'pauseBackdrop').");
                return;
            }

            menuKicker = backdrop.Q<Label>("menuKicker");
            menuTitle = backdrop.Q<Label>("menuTitle");
            resumeButton = backdrop.Q<Button>("resumeButton");
            saveButton = backdrop.Q<Button>("saveButton");
            loadButton = backdrop.Q<Button>("loadButton");
            saveMetaLabel = backdrop.Q<Label>("saveMetaLabel");
            mainMenuButton = backdrop.Q<Button>("mainMenuButton");
            quitButton = backdrop.Q<Button>("quitButton");
            closeButton = backdrop.Q<Button>("closeButton");
            resetDefaultsButton = backdrop.Q<Button>("resetDefaultsButton");
            statusLabel = backdrop.Q<Label>("statusLabel");

            tabAudio = backdrop.Q<Button>("tabAudio");
            tabControls = backdrop.Q<Button>("tabControls");
            tabGraphics = backdrop.Q<Button>("tabGraphics");
            panelAudio = backdrop.Q<VisualElement>("panelAudio");
            panelControls = backdrop.Q<VisualElement>("panelControls");
            panelGraphics = backdrop.Q<VisualElement>("panelGraphics");

            masterSlider = backdrop.Q<Slider>("masterVolumeSlider");
            masterValue = backdrop.Q<Label>("masterVolumeValue");
            musicSlider = backdrop.Q<Slider>("musicVolumeSlider");
            musicValue = backdrop.Q<Label>("musicVolumeValue");
            sfxSlider = backdrop.Q<Slider>("sfxVolumeSlider");
            sfxValue = backdrop.Q<Label>("sfxVolumeValue");
            uiSlider = backdrop.Q<Slider>("uiVolumeSlider");
            uiValue = backdrop.Q<Label>("uiVolumeValue");
            ambienceSlider = backdrop.Q<Slider>("ambienceVolumeSlider");
            ambienceValue = backdrop.Q<Label>("ambienceVolumeValue");

            sensitivitySlider = backdrop.Q<Slider>("mouseSensitivitySlider");
            sensitivityValue = backdrop.Q<Label>("mouseSensitivityValue");
            invertYToggle = backdrop.Q<Toggle>("invertYToggle");
            cameraShakeToggle = backdrop.Q<Toggle>("cameraShakeToggle");

            postProcessToggle = backdrop.Q<Toggle>("postProcessToggle");
            bloomToggle = backdrop.Q<Toggle>("bloomToggle");
            vignetteToggle = backdrop.Q<Toggle>("vignetteToggle");
            qualityDropdown = backdrop.Q<DropdownField>("qualityDropdown");
            fullscreenToggle = backdrop.Q<Toggle>("fullscreenToggle");
            vsyncToggle = backdrop.Q<Toggle>("vsyncToggle");

            if (qualityDropdown != null)
                qualityDropdown.choices = new List<string>(QualitySettings.names);

            BindCallbacks();
            SelectTab(0);
        }

        private void BindCallbacks()
        {
            if (resumeButton != null) resumeButton.clicked += Close;
            if (closeButton != null) closeButton.clicked += Close;
            if (saveButton != null) saveButton.clicked += HandleSaveClicked;
            if (loadButton != null) loadButton.clicked += HandleLoadClicked;
            if (mainMenuButton != null) mainMenuButton.clicked += HandleMainMenuClicked;
            if (quitButton != null) quitButton.clicked += HandleQuitClicked;
            if (resetDefaultsButton != null) resetDefaultsButton.clicked += HandleResetDefaults;

            if (tabAudio != null) tabAudio.clicked += () => SelectTab(0);
            if (tabControls != null) tabControls.clicked += () => SelectTab(1);
            if (tabGraphics != null) tabGraphics.clicked += () => SelectTab(2);

            BindPercentSlider(masterSlider, masterValue, v => { GameSettings.Current.masterVolume = v; ApplyAudio(); SaveSettings("Master volume updated."); });
            BindPercentSlider(musicSlider, musicValue, v => { GameSettings.Current.musicVolume = v; ApplyAudio(); SaveSettings("Music volume updated."); });
            BindPercentSlider(sfxSlider, sfxValue, v => { GameSettings.Current.sfxVolume = v; ApplyAudio(); SaveSettings("SFX volume updated."); });
            BindPercentSlider(uiSlider, uiValue, v => { GameSettings.Current.uiVolume = v; ApplyAudio(); SaveSettings("UI volume updated."); });
            BindPercentSlider(ambienceSlider, ambienceValue, v => { GameSettings.Current.ambienceVolume = v; ApplyAudio(); SaveSettings("Ambience volume updated."); });

            if (sensitivitySlider != null)
            {
                sensitivitySlider.RegisterValueChangedCallback(evt =>
                {
                    GameSettings.Current.mouseSensitivity = evt.newValue;
                    if (sensitivityValue != null) sensitivityValue.text = $"{evt.newValue:0.00}x";
                    SaveSettings("Mouse sensitivity updated.");
                });
            }

            if (invertYToggle != null)
            {
                invertYToggle.RegisterValueChangedCallback(evt =>
                {
                    GameSettings.Current.invertY = evt.newValue;
                    SaveSettings("Controls updated.");
                });
            }

            if (cameraShakeToggle != null)
            {
                cameraShakeToggle.RegisterValueChangedCallback(evt =>
                {
                    GameSettings.Current.cameraShake = evt.newValue;
                    SaveSettings("Camera shake updated.");
                });
            }

            if (postProcessToggle != null)
            {
                postProcessToggle.RegisterValueChangedCallback(evt =>
                {
                    GameSettings.Current.postProcessing = evt.newValue;
                    ApplyGraphics();
                    SaveSettings("Post-processing updated.");
                });
            }

            if (bloomToggle != null)
            {
                bloomToggle.RegisterValueChangedCallback(evt =>
                {
                    GameSettings.Current.bloom = evt.newValue;
                    ApplyGraphics();
                    SaveSettings("Bloom updated.");
                });
            }

            if (vignetteToggle != null)
            {
                vignetteToggle.RegisterValueChangedCallback(evt =>
                {
                    GameSettings.Current.vignette = evt.newValue;
                    ApplyGraphics();
                    SaveSettings("Vignette updated.");
                });
            }

            if (qualityDropdown != null)
            {
                qualityDropdown.RegisterValueChangedCallback(evt =>
                {
                    int idx = qualityDropdown.index;
                    if (idx >= 0)
                    {
                        GameSettings.Current.qualityLevel = idx;
                        ApplyGraphics();
                        SaveSettings($"Quality set to {evt.newValue}.");
                    }
                });
            }

            if (fullscreenToggle != null)
            {
                fullscreenToggle.RegisterValueChangedCallback(evt =>
                {
                    GameSettings.Current.fullscreen = evt.newValue;
                    ApplyGraphics();
                    SaveSettings("Display mode updated.");
                });
            }

            if (vsyncToggle != null)
            {
                vsyncToggle.RegisterValueChangedCallback(evt =>
                {
                    GameSettings.Current.vsync = evt.newValue;
                    ApplyGraphics();
                    SaveSettings("VSync updated.");
                });
            }
        }

        private static void BindPercentSlider(Slider slider, Label valueLabel, Action<float> onChanged)
        {
            if (slider == null) return;
            slider.RegisterValueChangedCallback(evt =>
            {
                if (valueLabel != null) valueLabel.text = Mathf.RoundToInt(evt.newValue * 100f) + "%";
                onChanged(evt.newValue);
            });
        }

        private void SelectTab(int index)
        {
            tabAudio?.EnableInClassList("pause-tab-btn-active", index == 0);
            tabControls?.EnableInClassList("pause-tab-btn-active", index == 1);
            tabGraphics?.EnableInClassList("pause-tab-btn-active", index == 2);

            panelAudio?.EnableInClassList("pause-hidden", index != 0);
            panelControls?.EnableInClassList("pause-hidden", index != 1);
            panelGraphics?.EnableInClassList("pause-hidden", index != 2);
        }

        private void ApplyModeLayout()
        {
            bool inGame = mode == PauseMenuMode.InGame;
            if (menuKicker != null) menuKicker.text = inGame ? "GAME PAUSED" : "MAIN MENU";
            if (menuTitle != null) menuTitle.text = inGame ? "PAUSED" : "SETTINGS";

            resumeButton?.EnableInClassList("pause-hidden", !inGame);
            saveButton?.EnableInClassList("pause-hidden", !inGame);
            mainMenuButton?.EnableInClassList("pause-hidden", !inGame);
            RefreshSaveUi();
        }

        private void RefreshSaveUi()
        {
            bool hasSave = GameSaveService.HasSave();
            if (loadButton != null) loadButton.SetEnabled(hasSave);
            if (saveMetaLabel != null) saveMetaLabel.text = GameSaveService.GetSaveSummary();
        }

        private void SetOpen(bool open, bool notify)
        {
            IsOpen = open;
            if (backdrop != null)
            {
                backdrop.EnableInClassList("pause-hidden", !open);
                backdrop.pickingMode = open ? PickingMode.Position : PickingMode.Ignore;
            }

            if (open)
            {
                SyncControlsFromSettings();
                RefreshSaveUi();
                if (mode == PauseMenuMode.InGame)
                {
                    if (pauseTimeScaleInGame && !timeScalePaused)
                    {
                        previousTimeScale = Time.timeScale;
                        Time.timeScale = 0f;
                        timeScalePaused = true;
                    }
                    if (gameManager != null) gameManager.PrototypeInputBlocked = true;
                }
                if (notify) Paused?.Invoke();
            }
            else
            {
                RestoreTimeScale();
                if (mode == PauseMenuMode.InGame && gameManager != null)
                    gameManager.PrototypeInputBlocked = false;
                if (notify) Resumed?.Invoke();
            }
        }

        private void RestoreTimeScale()
        {
            if (!timeScalePaused) return;
            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            timeScalePaused = false;
        }

        private void SyncControlsFromSettings()
        {
            var s = GameSettings.Current;
            SetSliderPercent(masterSlider, masterValue, s.masterVolume);
            SetSliderPercent(musicSlider, musicValue, s.musicVolume);
            SetSliderPercent(sfxSlider, sfxValue, s.sfxVolume);
            SetSliderPercent(uiSlider, uiValue, s.uiVolume);
            SetSliderPercent(ambienceSlider, ambienceValue, s.ambienceVolume);

            if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(s.mouseSensitivity);
            if (sensitivityValue != null) sensitivityValue.text = $"{s.mouseSensitivity:0.00}x";
            invertYToggle?.SetValueWithoutNotify(s.invertY);
            cameraShakeToggle?.SetValueWithoutNotify(s.cameraShake);

            postProcessToggle?.SetValueWithoutNotify(s.postProcessing);
            bloomToggle?.SetValueWithoutNotify(s.bloom);
            vignetteToggle?.SetValueWithoutNotify(s.vignette);
            if (qualityDropdown != null && qualityDropdown.choices != null && qualityDropdown.choices.Count > 0)
            {
                int idx = Mathf.Clamp(s.qualityLevel, 0, qualityDropdown.choices.Count - 1);
                qualityDropdown.SetValueWithoutNotify(qualityDropdown.choices[idx]);
            }
            fullscreenToggle?.SetValueWithoutNotify(s.fullscreen);
            vsyncToggle?.SetValueWithoutNotify(s.vsync);
        }

        private static void SetSliderPercent(Slider slider, Label label, float value)
        {
            slider?.SetValueWithoutNotify(value);
            if (label != null) label.text = Mathf.RoundToInt(value * 100f) + "%";
        }

        private void SaveSettings(string feedback)
        {
            GameSettings.Save();
            SetStatus(feedback);
        }

        private void SetStatus(string message)
        {
            if (statusLabel != null) statusLabel.text = message;
        }

        private void ApplyAllSettings()
        {
            ApplyAudio();
            ApplyGraphics();
        }

        private void ApplyAudio()
        {
            var s = GameSettings.Current;
            AudioListener.volume = s.masterVolume;

            if (audioMixer != null)
            {
                TrySetMixerVolume(masterVolumeParam, s.masterVolume);
                TrySetMixerVolume(musicVolumeParam, s.musicVolume);
                TrySetMixerVolume(sfxVolumeParam, s.sfxVolume);
                TrySetMixerVolume(uiVolumeParam, s.uiVolume);
                TrySetMixerVolume(ambienceVolumeParam, s.ambienceVolume);
            }

            ApplySourceGroup(musicSources, s.musicVolume);
            ApplySourceGroup(sfxSources, s.sfxVolume);
            ApplySourceGroup(uiSources, s.uiVolume);
            ApplySourceGroup(ambienceSources, s.ambienceVolume);
        }

        private void TrySetMixerVolume(string paramName, float linear)
        {
            if (!string.IsNullOrEmpty(paramName))
                audioMixer.SetFloat(paramName, GameSettings.LinearToDecibels(linear));
        }

        private static void ApplySourceGroup(AudioSource[] sources, float volume)
        {
            if (sources == null) return;
            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] != null) sources[i].volume = volume;
            }
        }

        private void ApplyGraphics()
        {
            var s = GameSettings.Current;

            if (s.qualityLevel >= 0 && s.qualityLevel < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != s.qualityLevel)
                QualitySettings.SetQualityLevel(s.qualityLevel, true);

            QualitySettings.vSyncCount = s.vsync ? 1 : 0;
            Screen.fullScreen = s.fullscreen;

            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam != null)
            {
                var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
                if (urpCam != null) urpCam.renderPostProcessing = s.postProcessing;
            }

            Volume vol = postProcessVolume != null ? postProcessVolume : FindAnyObjectByType<Volume>();
            if (vol != null)
            {
                vol.enabled = s.postProcessing;
                if (vol.profile != null)
                {
                    if (vol.profile.TryGet<Bloom>(out var bloom)) bloom.active = s.postProcessing && s.bloom;
                    if (vol.profile.TryGet<Vignette>(out var vignette)) vignette.active = s.postProcessing && s.vignette;
                }
            }
        }

        private void HandleSaveClicked()
        {
            if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
            if (GameSaveService.Save(gameManager))
            {
                RefreshSaveUi();
                SetStatus("Game saved.");
                GameSaved?.Invoke();
            }
            else
            {
                SetStatus("Save failed: no active GameManager.");
            }
        }

        private void HandleLoadClicked()
        {
            if (!GameSaveService.HasSave())
            {
                SetStatus("No save file found.");
                return;
            }

            if (mode == PauseMenuMode.MainMenu && !string.IsNullOrWhiteSpace(gameplayScenePath))
            {
                Close();
                GameLoaded?.Invoke();
                SceneFlow.TryLoad(gameplayScenePath, sceneFlow);
                return;
            }

            if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
            if (GameSaveService.TryLoad(gameManager))
            {
                SetStatus("Game loaded.");
                GameLoaded?.Invoke();
                Close();
            }
            else
            {
                SetStatus("Could not load save file.");
            }
        }

        private void HandleMainMenuClicked()
        {
            Close();
            ReturnToMainMenuRequested?.Invoke();
            if (!string.IsNullOrWhiteSpace(mainMenuScenePath))
                SceneFlow.TryLoad(mainMenuScenePath, sceneFlow);
        }

        private void HandleQuitClicked()
        {
            RestoreTimeScale();
            QuitRequested?.Invoke();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void HandleResetDefaults()
        {
            GameSettings.ResetToDefaults();
            SyncControlsFromSettings();
            ApplyAllSettings();
            SetStatus("Defaults restored.");
        }
    }
}
