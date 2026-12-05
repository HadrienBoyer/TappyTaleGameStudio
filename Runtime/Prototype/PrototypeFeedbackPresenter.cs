using System.Collections.Generic;
using TappyTale.GameEditor.Data;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UIElements;

namespace TappyTale.Runtime.Prototype
{
    public enum ToastPosition { Center, Left, Right, Top, Bottom }

    public sealed class PrototypeFeedbackPresenter : MonoBehaviour
    {
        [SerializeField] private FeedbackEventChannel feedbackChannel;
        [SerializeField] private Camera worldCamera;
        [SerializeField, Min(0.1f)] private float floatingDuration = 0.9f;

        private sealed class FloatingLabel
        {
            public Label Element;
            public Transform Target;
            public Vector3 Offset;
            public Vector3 Position;
            public float Age;
        }

        private readonly List<FloatingLabel> activeLabels = new List<FloatingLabel>(24);
        private readonly List<Renderer> targetRenderers = new List<Renderer>(8);
        private ObjectPool<FloatingLabel> pool;

        private OverlayUI.OverlayHandle handle;
        private VisualElement floatingLayer;
        private VisualElement toastAnchor;
        private VisualElement toast;
        private VisualElement toastAccent;
        private Label toastText;

        private bool toastVisible;
        private Color accent;
        private Vector2 toastEntrance;
        private float toastAge;
        private float toastDuration;

        public void SetChannel(FeedbackEventChannel channel)
        {
            if (feedbackChannel == channel) return;
            if (isActiveAndEnabled && feedbackChannel != null)
                feedbackChannel.FloatingTextRequested -= ShowFloatingText;
            feedbackChannel = channel;
            if (isActiveAndEnabled && Application.IsPlaying(gameObject) && feedbackChannel != null)
                feedbackChannel.FloatingTextRequested += ShowFloatingText;
        }

        private void Awake()
        {
            handle = OverlayUI.CreateDocument(transform, "Prototype Feedback", 20, blockInput: false);

            floatingLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            floatingLayer.AddToClassList("tt-feedback-layer");
            handle.Root.Add(floatingLayer);

            pool = new ObjectPool<FloatingLabel>(CreateLabel, actionOnRelease: ReleaseLabel,
                actionOnDestroy: DestroyLabel, maxSize: 48);

            toastAnchor = new VisualElement { pickingMode = PickingMode.Ignore };
            toastAnchor.AddToClassList("tt-toast-anchor");
            toastAnchor.AddToClassList("tt-toast-pos-center");

            toast = new VisualElement { pickingMode = PickingMode.Ignore };
            toast.AddToClassList("tt-toast");

            toastAccent = new VisualElement { pickingMode = PickingMode.Ignore };
            toastAccent.AddToClassList("tt-toast-accent");
            toast.Add(toastAccent);

            toastText = new Label { pickingMode = PickingMode.Ignore };
            toastText.AddToClassList("tt-toast-message");
            toast.Add(toastText);

            toastAnchor.Add(toast);
            handle.Root.Add(toastAnchor);
            HideToast();
        }

        private void OnEnable()
        {
            if (feedbackChannel != null) feedbackChannel.FloatingTextRequested += ShowFloatingText;
        }

        private void OnDisable()
        {
            if (feedbackChannel != null) feedbackChannel.FloatingTextRequested -= ShowFloatingText;
            ClearFloatingText();
            HideToast();
        }

        private void OnDestroy()
        {
            pool?.Dispose();
            pool = null;
            handle?.Dispose();
            handle = null;
        }

        public void ClearFloatingText()
        {
            foreach (FloatingLabel label in activeLabels) pool.Release(label);
            activeLabels.Clear();
        }

        public void ShowToast(string message, ToastPosition position = ToastPosition.Center,
            float seconds = 2.6f, FeedbackCueSO cue = null, Color? tint = null)
        {
            if (this == null || !isActiveAndEnabled || string.IsNullOrWhiteSpace(message) || toast == null) return;

            toastAnchor.RemoveFromClassList("tt-toast-pos-center");
            toastAnchor.RemoveFromClassList("tt-toast-pos-top");
            toastAnchor.RemoveFromClassList("tt-toast-pos-bottom");
            toastAnchor.RemoveFromClassList("tt-toast-pos-left");
            toastAnchor.RemoveFromClassList("tt-toast-pos-right");

            Vector2 anchor = new Vector2(0.5f, 0.5f);
            toastEntrance = Vector2.zero;
            switch (position)
            {
                case ToastPosition.Left:
                    toastAnchor.AddToClassList("tt-toast-pos-left");
                    anchor.x = 0f;
                    toastEntrance = Vector2.left;
                    break;
                case ToastPosition.Right:
                    toastAnchor.AddToClassList("tt-toast-pos-right");
                    anchor.x = 1f;
                    toastEntrance = Vector2.right;
                    break;
                case ToastPosition.Top:
                    toastAnchor.AddToClassList("tt-toast-pos-top");
                    anchor.y = 1f;
                    toastEntrance = Vector2.down;
                    break;
                case ToastPosition.Bottom:
                    toastAnchor.AddToClassList("tt-toast-pos-bottom");
                    anchor.y = 0f;
                    toastEntrance = Vector2.up;
                    break;
                default:
                    toastAnchor.AddToClassList("tt-toast-pos-center");
                    break;
            }

            toastText.text = message;
            accent = tint ?? new Color(1f, 0.81f, 0.38f);
            toastAccent.style.backgroundColor = accent;
            toastAge = 0f;
            toastDuration = seconds > 0f ? Mathf.Max(0.4f, seconds) : float.PositiveInfinity;
            toastVisible = true;
            toastAnchor.style.display = DisplayStyle.Flex;
            AnimateToast();

            if (cue != null && feedbackChannel != null)
            {
                Camera camera = ActiveCamera();
                Vector3 effectPosition = Vector3.zero;
                if (camera != null)
                {
                    Vector2 viewport = Vector2.Lerp(anchor, Vector2.one * 0.5f, 0.35f);
                    effectPosition = camera.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, camera.nearClipPlane + 3f));
                }
                feedbackChannel.Play(cue, effectPosition);
            }
        }

        public void HideToast()
        {
            toastVisible = false;
            if (toastAnchor != null) toastAnchor.style.display = DisplayStyle.None;
        }

        public void ShowFloatingText(string message, Vector3 position, Transform target, Color color)
        {
            if (this == null || !isActiveAndEnabled || string.IsNullOrWhiteSpace(message) || pool == null) return;
            if (activeLabels.Count >= 48)
            {
                pool.Release(activeLabels[0]);
                activeLabels.RemoveAt(0);
            }

            FloatingLabel label = pool.Get();
            label.Element.text = message;
            label.Element.style.color = color;
            label.Target = target;
            label.Age = 0f;
            label.Position = position;
            if (target != null)
            {
                target.GetComponentsInChildren(false, targetRenderers);
                float top = target.position.y + 0.75f;
                foreach (Renderer renderer in targetRenderers)
                {
                    if (renderer.enabled && renderer is not (ParticleSystemRenderer or LineRenderer))
                        top = Mathf.Max(top, renderer.bounds.max.y);
                }
                targetRenderers.Clear();
                label.Offset = new Vector3(0f, top - target.position.y + 0.16f, 0f);
                label.Position = target.position + label.Offset;
            }

            label.Element.style.opacity = 0f;
            label.Element.style.display = DisplayStyle.Flex;
            activeLabels.Add(label);
        }

        private FloatingLabel CreateLabel()
        {
            var element = new Label { pickingMode = PickingMode.Ignore };
            element.AddToClassList("tt-floating-label");
            element.style.display = DisplayStyle.None;
            floatingLayer.Add(element);
            return new FloatingLabel { Element = element };
        }

        private static void ReleaseLabel(FloatingLabel label)
        {
            label.Target = null;
            if (label.Element != null) label.Element.style.display = DisplayStyle.None;
        }

        private static void DestroyLabel(FloatingLabel label)
        {
            label.Element?.RemoveFromHierarchy();
        }

        private Camera ActiveCamera()
        {
            if (worldCamera == null || !worldCamera.isActiveAndEnabled) worldCamera = Camera.main;
            return worldCamera;
        }

        private void LateUpdate()
        {
            Camera camera = activeLabels.Count > 0 ? ActiveCamera() : null;
            IPanel panel = handle != null && handle.Root != null ? handle.Root.panel : null;

            for (int i = activeLabels.Count - 1; i >= 0; i--)
            {
                FloatingLabel label = activeLabels[i];
                label.Age += Time.unscaledDeltaTime;
                float progress = label.Age / Mathf.Max(0.1f, floatingDuration);
                if (progress >= 1f)
                {
                    activeLabels.RemoveAt(i);
                    pool.Release(label);
                    continue;
                }
                if (label.Target != null && label.Target.gameObject.activeInHierarchy)
                    label.Position = label.Target.position + label.Offset;

                bool visible = false;
                if (camera != null && panel != null)
                {
                    Vector3 screenPoint = camera.WorldToScreenPoint(label.Position);
                    if (screenPoint.z > 0f)
                    {
                        Vector2 panelPos = RuntimePanelUtils.CameraTransformWorldToPanel(panel, label.Position, camera);
                        label.Element.style.left = panelPos.x - 130f;
                        label.Element.style.top = panelPos.y - 22f - (48f * progress);
                        visible = true;
                    }
                }
                label.Element.style.opacity = visible ? Mathf.Min(1f, (1f - progress) * 3f) : 0f;
            }

            if (!toastVisible) return;
            toastAge += Time.unscaledDeltaTime;
            if (toastAge >= toastDuration) HideToast();
            else AnimateToast();
        }

        private void AnimateToast()
        {
            float entrance = Mathf.Clamp01(toastAge / 0.24f);
            float exit = Mathf.Clamp01((toastDuration - toastAge) / 0.22f);
            float slide = (1f - entrance) * (1f - entrance);

            float dx = toastEntrance.x * 80f * slide;
            float dy = toastEntrance.y * 56f * slide;
            toast.style.translate = new Translate(dx, dy);

            float scale = toastEntrance == Vector2.zero ? (1f - 0.1f * slide) : 1f;
            toast.style.scale = new Scale(new Vector2(scale, scale));
            toast.style.opacity = Mathf.Min(entrance, exit);
            toastAccent.style.backgroundColor = Color.Lerp(accent, Color.white, slide * 0.8f);
        }
    }
}
