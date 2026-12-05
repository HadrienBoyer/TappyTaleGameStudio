using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace TappyTale.Runtime
{
    [Serializable]
    public sealed class SceneFlowSettings
    {
        [Tooltip("One non-empty hint is chosen at random unless the caller supplies a hint.")]
        [TextArea(2, 4)] public string[] hints =
        {
            "Use the dash to close the gap or dodge an incoming hit.",
            "Look for keys before approaching locked chests."
        };
        [Min(0f)] public float minimumLoadingSeconds = 1.5f;
        public bool waitForContinue;
        [Min(0f)] public float fadeSeconds = 0.25f;
    }

    /// <summary>Loads one Build Profile scene at a time with an unscaled UI Toolkit overlay.</summary>
    [AddComponentMenu("")]
    public sealed class SceneFlow : MonoBehaviour
    {
        private static SceneFlow active;
        public static bool IsLoading => active != null;

        private OverlayUI.OverlayHandle handle;
        private VisualElement overlayRoot;
        private Label status;
        private VisualElement progressFill;
        private AsyncOperation operation;

        public static bool TryLoad(string scenePath, SceneFlowSettings settings = null, string hint = null)
        {
            if (IsLoading || !Application.isPlaying) return false;
            if (string.IsNullOrWhiteSpace(scenePath) || !Application.CanStreamedLevelBeLoaded(scenePath))
            {
                Debug.LogWarning($"[SceneFlow] Scene '{scenePath}' must be enabled in the active Build Profile.");
                return false;
            }

            var root = new GameObject("Scene Flow");
            DontDestroyOnLoad(root);
            active = root.AddComponent<SceneFlow>();
            active.StartCoroutine(active.Load(scenePath, settings ?? new SceneFlowSettings(), hint));
            return true;
        }

        private IEnumerator Load(string scenePath, SceneFlowSettings settings, string hint)
        {
            float minimumSeconds = Mathf.Max(0f, settings.minimumLoadingSeconds);
            float fadeSeconds = Mathf.Max(0f, settings.fadeSeconds);
            BuildOverlay(hint ?? PickHint(settings.hints));
            yield return null; // Render the overlay before starting scene work.
            float startedAt = Time.unscaledTime;

            operation = BeginLoad(scenePath);
            if (operation == null)
            {
                Destroy(gameObject);
                yield break;
            }
            operation.allowSceneActivation = false;
            while (true)
            {
                float elapsed = Time.unscaledTime - startedAt;
                float timeProgress = minimumSeconds > 0f ? Mathf.Clamp01(elapsed / minimumSeconds) : 1f;
                float realProgress = Mathf.Clamp01(operation.progress / 0.9f);
                SetProgress(Mathf.Min(realProgress, timeProgress));
                if (realProgress >= 1f && timeProgress >= 1f) break;
                yield return null;
            }

            if (settings.waitForContinue)
            {
                status.text = "PRESS [SPACE/X] TO CONTINUE";
                yield return null;
                while (!ContinuePressed()) yield return null;
            }

            status.text = "ENTERING SCENE…";
            operation.allowSceneActivation = true;
            yield return operation;
            operation = null;
            yield return null; // Allow the destination scene to draw under the fade.

            float fadeStart = Time.unscaledTime;
            while (fadeSeconds > 0f)
            {
                float elapsed = Time.unscaledTime - fadeStart;
                if (elapsed >= fadeSeconds) break;
                overlayRoot.style.opacity = 1f - elapsed / fadeSeconds;
                yield return null;
            }
            Destroy(gameObject);
        }

        private static AsyncOperation BeginLoad(string scenePath)
        {
            try
            {
                return SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return null;
            }
        }

        private void OnDestroy()
        {
            // Never leave Unity's async operation queue blocked if this overlay is destroyed.
            if (operation != null && !operation.isDone) operation.allowSceneActivation = true;
            handle?.Dispose();
            handle = null;
            if (active == this) active = null;
        }

        private static bool ContinuePressed()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) ||
                (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame));
        }

        private static string PickHint(string[] hints)
        {
            if (hints == null || hints.Length == 0) return string.Empty;
            int first = UnityEngine.Random.Range(0, hints.Length);
            for (int i = 0; i < hints.Length; i++)
            {
                string hint = hints[(first + i) % hints.Length];
                if (!string.IsNullOrWhiteSpace(hint)) return hint;
            }
            return string.Empty;
        }

        private void SetProgress(float value)
        {
            if (progressFill != null)
                progressFill.style.width = Length.Percent(Mathf.Clamp01(value) * 100f);
        }

        private void BuildOverlay(string hint)
        {
            handle = OverlayUI.CreateDocument(transform, "Loading Screen", 1000, blockInput: true);
            overlayRoot = new VisualElement();
            overlayRoot.AddToClassList("tt-sceneflow-root");

            var title = new Label("LOADING");
            title.AddToClassList("tt-sceneflow-title");
            overlayRoot.Add(title);

            var hintLabel = new Label(hint);
            hintLabel.AddToClassList("tt-sceneflow-hint");
            overlayRoot.Add(hintLabel);

            var track = new VisualElement();
            track.AddToClassList("tt-sceneflow-track");
            progressFill = new VisualElement();
            progressFill.AddToClassList("tt-sceneflow-fill");
            track.Add(progressFill);
            overlayRoot.Add(track);

            status = new Label(string.Empty);
            status.AddToClassList("tt-sceneflow-status");
            overlayRoot.Add(status);

            handle.Root.Add(overlayRoot);
            SetProgress(0f);
        }
    }
}
