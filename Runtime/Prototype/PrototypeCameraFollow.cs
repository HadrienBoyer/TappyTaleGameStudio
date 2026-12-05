using TappyTale.GameEditor.Data;
using UnityEngine;

namespace TappyTale.Runtime.Prototype
{
    /// <summary>
    /// Crisp isometric/diorama camera following the active Player from HotspotRuntimeSet,
    /// with tactile micro-screen-shake subscribed to FeedbackEventChannel.
    /// Zero allocations in LateUpdate().
    /// </summary>
    public sealed class PrototypeCameraFollow : MonoBehaviour
    {
        [SerializeField] private HotspotRuntimeSet activeHotspots;
        [SerializeField] private FeedbackEventChannel feedbackChannel;
        [SerializeField] private Vector3 isometricOffset = new Vector3(-9f, 13.5f, -9f);
        [SerializeField] private float followSmoothTime = 0.14f;
        [SerializeField] private float lookAheadDistance = 1.1f;
        [SerializeField] private float shakeDecay = 8f;

        [Header("Dialogue shot")]
        [SerializeField, Range(8f, 45f)] private float dialoguePitch = 22f;
        [SerializeField, Range(15f, 70f)] private float dialogueShoulderAngle = 42f;
        [SerializeField, Min(1f)] private float dialogueDistance = 3.8f;

        private Camera view;
        private Transform dialogueFocus;
        private Vector3 focusLocalPoint;
        private Vector3 aimOffset;
        private Vector3 aimVelocity;
        private float gameplayOrthoSize;
        private float sizeVelocity;
        private bool restoringOrthoSize;

        private Transform target;
        private Vector3 followVelocity;
        private float shakeMagnitude;

        public void ConfigureReferences(HotspotRuntimeSet set, FeedbackEventChannel feedback)
        {
            Unsubscribe();
            activeHotspots = set;
            feedbackChannel = feedback;
            if (isActiveAndEnabled) Subscribe();
        }

        private void OnEnable()
        {
            view = GetComponent<Camera>();
            Subscribe();
            RefreshTarget();
        }

        private void OnDisable()
        {
            Unsubscribe();
            dialogueFocus = null;
            aimOffset = aimVelocity = followVelocity = Vector3.zero;
            if (restoringOrthoSize && view != null) view.orthographicSize = gameplayOrthoSize;
            restoringOrthoSize = false;
            sizeVelocity = 0f;
        }

        public void SetDialogueFocus(Transform focus)
        {
            if (focus == dialogueFocus) return;
            dialogueFocus = focus;
            focusLocalPoint = Vector3.zero;
            if (focus == null) return;

            // Character prefabs commonly place their root at their feet.
            if (focus.TryGetComponent(out CapsuleCollider body) && !body.isTrigger)
                focusLocalPoint = body.center;
            if (view != null && view.orthographic && !restoringOrthoSize)
            {
                gameplayOrthoSize = view.orthographicSize;
                restoringOrthoSize = true;
            }
        }

        private void Subscribe()
        {
            if (!Application.IsPlaying(gameObject)) return;
            if (activeHotspots != null) activeHotspots.Changed += RefreshTarget;
            if (feedbackChannel != null) feedbackChannel.CameraShakeRequested += HandleCameraShake;
        }

        private void Unsubscribe()
        {
            if (activeHotspots != null) activeHotspots.Changed -= RefreshTarget;
            if (feedbackChannel != null) feedbackChannel.CameraShakeRequested -= HandleCameraShake;
        }

        private void RefreshTarget()
        {
            if (activeHotspots == null) return;
            HotspotRuntimeBinding player = activeHotspots.FindFirstOfKind(HotspotKind.Player);
            target = player != null ? player.transform : null;
        }

        private void HandleCameraShake(float intensity)
        {
            shakeMagnitude = Mathf.Clamp(shakeMagnitude + intensity, 0f, 1.2f);
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                RefreshTarget();
                if (target == null) return;
            }

            Vector3 desiredPos = target.position + target.forward * lookAheadDistance + isometricOffset;
            Vector3 normalAim = target.position + Vector3.up * 0.5f;
            Vector3 aim = normalAim;
            float desiredSize = gameplayOrthoSize;
            if (dialogueFocus != null && dialogueFocus.gameObject.activeInHierarchy && view != null)
            {
                aim = dialogueFocus.TransformPoint(focusLocalPoint);
                desiredPos = DialoguePosition(aim, out desiredSize);
            }

            if (restoringOrthoSize && view != null)
            {
                view.orthographicSize = Mathf.SmoothDamp(view.orthographicSize, desiredSize, ref sizeVelocity, followSmoothTime);
                if (dialogueFocus == null && Mathf.Abs(view.orthographicSize - gameplayOrthoSize) < 0.001f)
                {
                    view.orthographicSize = gameplayOrthoSize;
                    restoringOrthoSize = false;
                    sizeVelocity = 0f;
                }
            }
            aimOffset = Vector3.SmoothDamp(aimOffset, aim - normalAim, ref aimVelocity, followSmoothTime);
            Vector3 smoothPos = Vector3.SmoothDamp(transform.position, desiredPos, ref followVelocity, followSmoothTime);

            if (shakeMagnitude > 0.001f)
            {
                float sx = (Mathf.PerlinNoise(Time.time * 42f, 0f) - 0.5f) * 2f * shakeMagnitude;
                float sy = (Mathf.PerlinNoise(0f, Time.time * 42f) - 0.5f) * 2f * shakeMagnitude;
                smoothPos += new Vector3(sx, sy, 0f);
                shakeMagnitude = Mathf.MoveTowards(shakeMagnitude, 0f, shakeDecay * Time.deltaTime);
            }

            transform.position = smoothPos;
            transform.LookAt(normalAim + aimOffset);
        }

        private Vector3 DialoguePosition(Vector3 aim, out float orthoSize)
        {
            Vector3 towardsSpeaker = Vector3.ProjectOnPlane(aim - target.position, Vector3.up);
            if (towardsSpeaker.sqrMagnitude < 0.0001f) towardsSpeaker = target.forward;
            Quaternion facing = Quaternion.LookRotation(towardsSpeaker, Vector3.up);
            target.rotation = Quaternion.RotateTowards(target.rotation, facing, 540f * Time.deltaTime);

            Quaternion shot = facing * Quaternion.Euler(dialoguePitch, -dialogueShoulderAngle, 0f);
            Vector3 direction = shot * Vector3.forward;
            Vector3 playerInShot = Quaternion.Inverse(shot) * (target.position + Vector3.up * 0.85f - aim);

            // Keep the foreground player near the left quarter, even on narrow screens.
            float halfHeight = Mathf.Max(Mathf.Abs(playerInShot.x) / (0.5f * Mathf.Max(0.1f, view.aspect)),
                Mathf.Max(1.15f, Mathf.Abs(playerInShot.y) + 1f));
            orthoSize = halfHeight;
            float halfFovTan = Mathf.Tan(0.5f * view.fieldOfView * Mathf.Deg2Rad);
            float playerDistance = Mathf.Max(dialogueDistance, halfHeight / halfFovTan);
            return aim - direction * (playerDistance + Mathf.Max(0f, -playerInShot.z));
        }
    }
}
