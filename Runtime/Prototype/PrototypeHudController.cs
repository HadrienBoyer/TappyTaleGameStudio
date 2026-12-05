using System.Collections.Generic;
using System.Text;
using TappyTale.GameEditor.Data;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TappyTale.Runtime.Prototype
{
    /// <summary>
    /// 100% event-driven UI Toolkit HUD for the prototype.
    /// Subscribes to runtime variables and level events and handles prototype outcome prompts.
    /// </summary>
    public sealed class PrototypeHudController : MonoBehaviour
    {
        [Header("SO Data & Channels")]
        [SerializeField] private LevelEventChannel eventChannel;
        [SerializeField] private FeedbackEventChannel feedbackChannel;
        [SerializeField] private PrototypeFeedbackPaletteSO feedbackPalette;
        [SerializeField] private IntVariable health;
        [SerializeField] private IntVariable coins;
        [SerializeField] private StringSetVariable keys;
        [SerializeField] private GameManager gameManager;

        [Header("Prototype Scene Flow")]
        [SerializeField] private string mainMenuScenePath;
        [SerializeField] private SceneFlowSettings sceneFlow = new SceneFlowSettings { waitForContinue = true };
        [SerializeField] private ToastPosition levelToastPosition = ToastPosition.Center;

        private enum RunState { Playing, Lost, Won, Menu }
        private RunState state;
        private int stateFrame;
        private float levelToastUntil;
        private string pendingNotice;
        private PrototypeFeedbackPresenter feedbackPresenter;

        private OverlayUI.OverlayHandle hudHandle;
        private VisualElement hudContainer;
        private Label levelText;
        private Label statsText;
        private VisualElement dialoguePanel;
        private Label dialogueText;
        private bool dialogueOpen;

        private IntVariable boundHealth;
        private IntVariable boundCoins;
        private StringSetVariable boundKeys;

        private readonly Queue<(string text, Transform focus)> dialogueQueue = new Queue<(string, Transform)>(8);
        private PrototypeCameraFollow dialogueCamera;
        private int dialogueLineFrame;
        private readonly StringBuilder builder = new StringBuilder(128);

        private InputAction advanceDialogueAction;
        private InputAction reloadLevelAction;
        private InputAction nextLevelAction;

        public void ConfigureReferences(
            LevelEventChannel levelEvents,
            FeedbackEventChannel feedback,
            PrototypeFeedbackPaletteSO palette,
            IntVariable hpVar,
            IntVariable coinsVar,
            StringSetVariable keysVar,
            GameManager manager)
        {
            Unsubscribe();
            CloseDialogue();
            eventChannel = levelEvents;
            feedbackChannel = feedback;
            if (feedbackPresenter != null) feedbackPresenter.SetChannel(feedback);
            feedbackPalette = palette;
            health = hpVar;
            coins = coinsVar;
            keys = keysVar;
            gameManager = manager;
            if (isActiveAndEnabled)
            {
                Subscribe();
                RefreshStatsText();
            }
        }

        public void ConfigureReferences(LevelEventChannel levelEvents, FeedbackEventChannel feedback,
            PrototypeFeedbackPaletteSO palette, GameManager manager)
        {
            ConfigureReferences(levelEvents, feedback, palette, null, null, null, manager);
        }

        private void Awake()
        {
            feedbackPresenter = GetComponent<PrototypeFeedbackPresenter>();
            if (feedbackPresenter == null) feedbackPresenter = gameObject.AddComponent<PrototypeFeedbackPresenter>();
            feedbackPresenter.SetChannel(feedbackChannel);
            BuildRuntimeHud();
            SetupShortcutActions();
        }

        private void OnEnable()
        {
            Subscribe();
            RefreshStatsText();
            if (gameManager != null) gameManager.PrototypeInputBlocked = state != RunState.Playing;
            advanceDialogueAction?.Enable();
            reloadLevelAction?.Enable();
            nextLevelAction?.Enable();
        }

        private void OnDisable()
        {
            Unsubscribe();
            CloseDialogue();
            if (gameManager != null) gameManager.PrototypeInputBlocked = false;
            advanceDialogueAction?.Disable();
            reloadLevelAction?.Disable();
            nextLevelAction?.Disable();
        }

        private void OnDestroy()
        {
            if (advanceDialogueAction != null) advanceDialogueAction.performed -= HandleAdvanceDialogue;
            if (reloadLevelAction != null) reloadLevelAction.performed -= HandleReloadLevel;
            if (nextLevelAction != null) nextLevelAction.performed -= HandleNextLevel;

            advanceDialogueAction?.Dispose();
            reloadLevelAction?.Dispose();
            nextLevelAction?.Dispose();

            hudHandle?.Dispose();
            hudHandle = null;
        }

        private void SetupShortcutActions()
        {
            advanceDialogueAction = new InputAction("AdvanceDialogue", InputActionType.Button);
            advanceDialogueAction.AddBinding("<Keyboard>/enter");
            advanceDialogueAction.AddBinding("<Keyboard>/e");
            advanceDialogueAction.AddBinding("<Gamepad>/buttonSouth");
            advanceDialogueAction.performed += HandleAdvanceDialogue;

            reloadLevelAction = new InputAction("ReloadLevel", InputActionType.Button);
            reloadLevelAction.AddBinding("<Keyboard>/r");
            reloadLevelAction.performed += HandleReloadLevel;

            nextLevelAction = new InputAction("NextLevel", InputActionType.Button);
            nextLevelAction.AddBinding("<Keyboard>/n");
            nextLevelAction.performed += HandleNextLevel;
        }

        private void Subscribe()
        {
            if (!Application.IsPlaying(gameObject)) return;
            if (eventChannel != null) eventChannel.RaisedWithSource += HandleLevelEvent;
            if (gameManager != null) gameManager.PlayerDataChanged += RebindStats;
            BindStats();
        }

        private void Unsubscribe()
        {
            if (eventChannel != null) eventChannel.RaisedWithSource -= HandleLevelEvent;
            if (gameManager != null) gameManager.PlayerDataChanged -= RebindStats;
            UnbindStats();
        }

        private void RebindStats()
        {
            UnbindStats();
            BindStats();
            RefreshStatsText();
        }

        private void BindStats()
        {
            PlayerData data = gameManager != null ? gameManager.PlayerData : null;
            boundHealth = data != null ? data.health : health;
            boundCoins = data != null ? data.coins : coins;
            boundKeys = data != null ? data.keys : keys;
            if (boundHealth != null) boundHealth.Changed += HandleHealthChanged;
            if (boundCoins != null) boundCoins.Changed += HandleIntChanged;
            if (boundKeys != null) boundKeys.Changed += HandleKeysChanged;
        }

        private void UnbindStats()
        {
            if (boundHealth != null) boundHealth.Changed -= HandleHealthChanged;
            if (boundCoins != null) boundCoins.Changed -= HandleIntChanged;
            if (boundKeys != null) boundKeys.Changed -= HandleKeysChanged;
        }

        private void HandleIntChanged(int _) => RefreshStatsText();

        private void HandleHealthChanged(int value)
        {
            RefreshStatsText();
            if (value <= 0 && state == RunState.Playing && gameManager != null && gameManager.CurrentLevel != null)
                ShowOutcome(RunState.Lost, "YOU LOSE!\n[R / Y] Restart   ·   [Escape / Pause] Main Menu",
                    new Color(1f, 0.39f, 0.36f));
        }

        private void HandleKeysChanged(IReadOnlyCollection<string> _) => RefreshStatsText();

        private void HandleLevelEvent(string payload, Transform source)
        {
            if (state != RunState.Playing || string.IsNullOrEmpty(payload)) return;

            if (payload.StartsWith("level.loaded:"))
            {
                CloseDialogue();
            }
            else if (payload.StartsWith("level.title:"))
            {
                string title = payload.Substring("level.title:".Length);
                if (hudContainer != null) hudContainer.style.display = DisplayStyle.Flex;
                if (levelText != null) levelText.text = title.ToUpperInvariant();
                pendingNotice = null;
                levelToastUntil = Time.unscaledTime + 2.6f;
                feedbackPresenter.ClearFloatingText();
                int index = gameManager != null ? gameManager.CurrentLevelIndex + 1 : 0;
                string welcome = index > 0 ? $"Level {index}: Welcome to {title}" : $"Welcome to {title}";
                feedbackPresenter.ShowToast(welcome, levelToastPosition, cue: GetToastCue(RunState.Playing));
            }
            else if (payload == "prototype.won")
            {
                ShowOutcome(RunState.Won, "YOU WON!\nPress any key to continue…", new Color(0.42f, 1f, 0.65f));
            }
            else if (payload.StartsWith("dialogue:"))
            {
                string raw = payload.Substring("dialogue:".Length).Replace("{playerName}", "Hero");
                string[] lines = raw.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (!string.IsNullOrEmpty(trimmed)) dialogueQueue.Enqueue((trimmed, source));
                }
                if (!dialogueOpen && dialogueQueue.Count > 0) ShowNextDialogueLine();
            }
            else if (payload.StartsWith("pickup:"))
            {
                ShowToast("PICKED UP: " + ItemDisplayName(payload.Substring("pickup:".Length)));
            }
            else if (payload.StartsWith("interact.locked:"))
            {
                ShowToast("LOCKED — REQUIRES KEY: " + ItemDisplayName(payload.Substring("interact.locked:".Length)));
            }
            else if (payload.StartsWith("interact:"))
            {
                ShowToast("INTERACTED: " + payload.Substring("interact:".Length));
            }
            else if (payload.StartsWith("defeated:"))
            {
                ShowToast("DEFEATED: " + payload.Substring("defeated:".Length));
            }
        }

        private void HandleAdvanceDialogue(InputAction.CallbackContext ctx)
        {
            if (state == RunState.Playing && !SceneFlow.IsLoading && dialogueOpen && Time.frameCount != dialogueLineFrame)
            {
                ShowNextDialogueLine();
            }
        }

        private void HandleReloadLevel(InputAction.CallbackContext ctx)
        {
            if (state == RunState.Playing && !SceneFlow.IsLoading && gameManager != null) gameManager.ReloadCurrentLevel();
        }

        private void HandleNextLevel(InputAction.CallbackContext ctx)
        {
            if (state == RunState.Playing && !SceneFlow.IsLoading && gameManager != null) gameManager.LoadNextLevel();
        }

        private void ShowNextDialogueLine()
        {
            if (dialogueQueue.Count == 0)
            {
                CloseDialogue();
                return;
            }

            var line = dialogueQueue.Dequeue();
            dialogueLineFrame = Time.frameCount;
            if (gameManager != null) gameManager.SetDialogueActive(true);
            if (dialogueCamera == null && Camera.main != null)
                dialogueCamera = Camera.main.GetComponent<PrototypeCameraFollow>();
            if (dialogueCamera != null) dialogueCamera.SetDialogueFocus(line.focus);

            dialogueOpen = true;
            if (dialoguePanel != null) dialoguePanel.style.display = DisplayStyle.Flex;
            if (dialogueText != null) dialogueText.text = line.text;

            if (feedbackChannel != null && feedbackPalette != null && feedbackPalette.onDialogueBlip != null)
            {
                feedbackChannel.Play(feedbackPalette.onDialogueBlip, Vector3.zero, null);
            }
        }

        private void CloseDialogue()
        {
            dialogueQueue.Clear();
            if (dialogueOpen)
            {
                dialogueOpen = false;
                if (dialoguePanel != null) dialoguePanel.style.display = DisplayStyle.None;
                if (gameManager != null) gameManager.SetDialogueActive(false);
            }
            if (dialogueCamera != null) dialogueCamera.SetDialogueFocus(null);
            dialogueCamera = null;
        }

        private void ShowToast(string message)
        {
            if (Time.unscaledTime < levelToastUntil)
            {
                pendingNotice = message;
                return;
            }
            feedbackPresenter.ShowToast(message, ToastPosition.Top);
        }

        private FeedbackCueSO GetToastCue(RunState runState)
        {
            if (feedbackPalette == null) return null;
            return runState switch
            {
                RunState.Won => feedbackPalette.onVictoryToast != null ? feedbackPalette.onVictoryToast : feedbackPalette.onEnemyDefeated,
                RunState.Lost => feedbackPalette.onDefeatToast != null ? feedbackPalette.onDefeatToast : feedbackPalette.onInteractLocked,
                _ => feedbackPalette.onLevelToast != null ? feedbackPalette.onLevelToast : feedbackPalette.onDialogueBlip
            };
        }

        private void ShowOutcome(RunState outcome, string message, Color tint)
        {
            state = outcome;
            stateFrame = Time.frameCount;
            pendingNotice = null;
            if (gameManager != null) gameManager.PrototypeInputBlocked = true;
            CloseDialogue();
            feedbackPresenter.ShowToast(message, seconds: 0f, cue: outcome == RunState.Menu ? null : GetToastCue(outcome), tint: tint);
        }

        private void OpenMainMenu()
        {
            if (!string.IsNullOrWhiteSpace(mainMenuScenePath) && SceneFlow.TryLoad(mainMenuScenePath, sceneFlow)) return;
            if (gameManager != null) gameManager.UnloadCurrentLevel();
            feedbackPresenter.ClearFloatingText();
            if (hudContainer != null) hudContainer.style.display = DisplayStyle.None;
            ShowOutcome(RunState.Menu, "MAIN MENU\n[Space / A] Start Game", new Color(1f, 0.81f, 0.38f));
        }

        private void Restart(bool firstLevel)
        {
            if (gameManager == null) return;
            if (firstLevel)
            {
                string scenePath = gameObject.scene.path;
                if (Application.CanStreamedLevelBeLoaded(scenePath) && SceneFlow.TryLoad(scenePath, sceneFlow)) return;
            }

            gameManager.UnloadCurrentLevel();
            if (firstLevel) gameManager.ResetRunState();
            state = RunState.Playing;
            gameManager.PrototypeInputBlocked = false;
            feedbackPresenter.HideToast();
            if (firstLevel) gameManager.LoadLevelByIndex(0);
            else gameManager.ReloadCurrentLevel();
        }

        private string ItemDisplayName(string key)
        {
            var item = gameManager != null && gameManager.Database != null ? gameManager.Database.FindItem(key) : null;
            return item != null ? item.displayName : key;
        }

        private void RefreshStatsText()
        {
            if (statsText == null) return;

            var keyNames = boundKeys != null ? boundKeys.Values : null;
            builder.Clear();
            builder.Append("HP: ").Append(boundHealth != null ? boundHealth.Value : 0);
            builder.Append("   |   COINS: ").Append(boundCoins != null ? boundCoins.Value : 0);
            builder.Append("   |   KEYS: ");
            if (keyNames == null || keyNames.Count == 0)
            {
                builder.Append("None");
            }
            else
            {
                bool first = true;
                foreach (string k in keyNames)
                {
                    if (!first) builder.Append(", ");
                    builder.Append(ItemDisplayName(k));
                    first = false;
                }
            }
            statsText.text = builder.ToString();
        }

        private void Update()
        {
            if (SceneFlow.IsLoading) return;
            if (state == RunState.Playing)
            {
                if (pendingNotice != null && Time.unscaledTime >= levelToastUntil)
                {
                    string message = pendingNotice;
                    pendingNotice = null;
                    ShowToast(message);
                }
                return;
            }
            if (Time.frameCount == stateFrame) return;

            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if (state == RunState.Lost)
            {
                if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame))
                    OpenMainMenu();
                else if ((keyboard != null && keyboard.rKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame))
                    Restart(false);
            }
            else if (state == RunState.Won)
            {
                if ((keyboard != null && keyboard.anyKey.wasPressedThisFrame) || (pad != null &&
                    (pad.buttonSouth.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
                     pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)))
                    OpenMainMenu();
            }
            else if ((keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)) ||
                     (pad != null && pad.buttonSouth.wasPressedThisFrame))
            {
                Restart(true);
            }
        }

        private void BuildRuntimeHud()
        {
            hudHandle = OverlayUI.CreateDocument(transform, "PrototypeHUD_UITK", 10, blockInput: false);

            hudContainer = new VisualElement { pickingMode = PickingMode.Ignore };
            hudContainer.AddToClassList("tt-overlay-root");

            // Top bar
            var topBar = new VisualElement { pickingMode = PickingMode.Ignore };
            topBar.AddToClassList("tt-hud-topbar");

            levelText = new Label("TAPPY TALE PROTOTYPE") { pickingMode = PickingMode.Ignore };
            levelText.AddToClassList("tt-hud-title");
            topBar.Add(levelText);

            statsText = new Label { pickingMode = PickingMode.Ignore };
            statsText.AddToClassList("tt-hud-stats");
            topBar.Add(statsText);

            hudContainer.Add(topBar);

            // Controls hint
            var hintText = new Label("WASD: Move  ·  SPACE/SHIFT: Dash  ·  LMB/J: Slash  ·  E: Interact  ·  R: Reload  ·  N: Next Level")
            {
                pickingMode = PickingMode.Ignore
            };
            hintText.AddToClassList("tt-hud-controls");
            hudContainer.Add(hintText);

            // Dialogue box
            dialoguePanel = new VisualElement { pickingMode = PickingMode.Ignore };
            dialoguePanel.AddToClassList("tt-hud-dialogue");
            dialoguePanel.style.display = DisplayStyle.None;

            dialogueText = new Label { pickingMode = PickingMode.Ignore };
            dialogueText.AddToClassList("tt-hud-dialogue-text");
            dialoguePanel.Add(dialogueText);

            var dialoguePrompt = new Label("[E / Enter] Continue") { pickingMode = PickingMode.Ignore };
            dialoguePrompt.AddToClassList("tt-hud-dialogue-prompt");
            dialoguePanel.Add(dialoguePrompt);

            hudContainer.Add(dialoguePanel);
            hudHandle.Root.Add(hudContainer);
        }
    }
}
