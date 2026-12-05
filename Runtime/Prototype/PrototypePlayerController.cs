using TappyTale.GameEditor.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TappyTale.Runtime.Prototype
{
    /// <summary>
    /// Generalist 3rd-person / isometric rogue-like CharacterController with crisp Bleak Sword DX-inspired
    /// game-feel: snappy acceleration/deceleration, directional dodge-dash, melee lunge slash, and contextual interact.
    /// Uses Unity's New Input System with zero per-frame allocations.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PrototypePlayerController : MonoBehaviour
    {
        [Header("SO References")]
        [SerializeField] private HotspotRuntimeSet activeHotspots;
        [SerializeField] private FeedbackEventChannel feedbackChannel;
        [SerializeField] private PrototypeFeedbackPaletteSO feedbackPalette;

        [Header("Locomotion (Snappy Diorama Feel)")]
        [SerializeField] private float baseMoveSpeed = 6.5f;
        [SerializeField] private float acceleration = 55f;
        [SerializeField] private float deceleration = 48f;
        [SerializeField] private float turnSpeed = 720f;
        [SerializeField] private float gravity = -24f;

        [Header("Dodge Dash")]
        [SerializeField] private float dashSpeed = 16f;
        [SerializeField] private float dashDuration = 0.14f;
        [SerializeField] private float dashCooldown = 0.45f;

        [Header("Melee Attack")]
        [SerializeField] private int baseAttackDamage = 1;
        [SerializeField] private float attackRange = 1.65f;
        [SerializeField] private float attackRadius = 1.15f;
        [SerializeField] private float attackLungeSpeed = 9f;
        [SerializeField] private float attackDuration = 0.12f;
        [SerializeField] private float attackCooldown = 0.30f;

        private CharacterController controller;
        private HotspotRuntimeBinding selfBinding;
        private TransformPunch punch;
        private Camera mainCamera;

        private InputAction moveAction;
        private InputAction dashAction;
        private InputAction attackAction;
        private InputAction interactAction;

        private Vector2 moveInput;
        private Vector3 planarVelocity;
        private float verticalVelocity;

        private float dashTimer;
        private float dashCooldownTimer;
        private Vector3 dashDirection;

        private float attackTimer;
        private float attackCooldownTimer;
        private Vector3 attackDirection;

        private float contactCooldown;
        private bool InputBlocked => SceneFlow.IsLoading ||
            (selfBinding != null && selfBinding.Manager != null && (selfBinding.Manager.PrototypeInputBlocked || selfBinding.Manager.DialogueBlocksPlayer));

        private readonly Collider[] hitBuffer = new Collider[16];

        public void ConfigureReferences(HotspotRuntimeSet set, FeedbackEventChannel feedback, PrototypeFeedbackPaletteSO palette)
        {
            activeHotspots = set;
            feedbackChannel = feedback;
            feedbackPalette = palette;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            selfBinding = GetComponent<HotspotRuntimeBinding>();
            punch = GetComponent<TransformPunch>();
            if (punch == null) punch = gameObject.AddComponent<TransformPunch>();

            SetupInputActions();
        }

        private void Start()
        {
            mainCamera = Camera.main;
            if (selfBinding == null) selfBinding = GetComponent<HotspotRuntimeBinding>();
            ApplyDefinitionStats();
        }

        private void OnEnable()
        {
            moveAction?.Enable();
            dashAction?.Enable();
            attackAction?.Enable();
            interactAction?.Enable();
        }

        private void OnDisable()
        {
            moveAction?.Disable();
            dashAction?.Disable();
            attackAction?.Disable();
            interactAction?.Disable();
        }

        private void OnDestroy()
        {
            if (dashAction != null) dashAction.performed -= HandleDashPerformed;
            if (attackAction != null) attackAction.performed -= HandleAttackPerformed;
            if (interactAction != null) interactAction.performed -= HandleInteractPerformed;

            moveAction?.Dispose();
            dashAction?.Dispose();
            attackAction?.Dispose();
            interactAction?.Dispose();
        }

        private void SetupInputActions()
        {
            moveAction = new InputAction("Move", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            moveAction.AddBinding("<Gamepad>/leftStick");

            dashAction = new InputAction("Dash", InputActionType.Button);
            dashAction.AddBinding("<Keyboard>/space");
            dashAction.AddBinding("<Keyboard>/leftShift");
            dashAction.AddBinding("<Gamepad>/buttonEast");
            dashAction.performed += HandleDashPerformed;

            attackAction = new InputAction("Attack", InputActionType.Button);
            attackAction.AddBinding("<Mouse>/leftButton");
            attackAction.AddBinding("<Keyboard>/j");
            attackAction.AddBinding("<Gamepad>/buttonWest");
            attackAction.performed += HandleAttackPerformed;

            interactAction = new InputAction("Interact", InputActionType.Button);
            interactAction.AddBinding("<Keyboard>/e");
            interactAction.AddBinding("<Gamepad>/buttonSouth");
            interactAction.performed += HandleInteractPerformed;
        }

        private void ApplyDefinitionStats()
        {
            if (selfBinding != null && selfBinding.Definition is PlayerDefinition playerDef)
            {
                if (playerDef.moveSpeed > 0.1f) baseMoveSpeed = playerDef.moveSpeed;
                if (playerDef.attackDamage > 0) baseAttackDamage = playerDef.attackDamage;
            }
        }

        private void HandleDashPerformed(InputAction.CallbackContext ctx)
        {
            if (InputBlocked || dashCooldownTimer > 0f || dashTimer > 0f) return;

            Vector3 desiredDir = ComputeWorldMoveDirection(moveAction.ReadValue<Vector2>());
            dashDirection = desiredDir.sqrMagnitude > 0.01f ? desiredDir : transform.forward;
            dashDirection.y = 0f;
            if (dashDirection.sqrMagnitude < 0.001f) dashDirection = Vector3.forward;
            dashDirection.Normalize();

            dashTimer = dashDuration;
            dashCooldownTimer = dashCooldown;
            transform.rotation = Quaternion.LookRotation(dashDirection, Vector3.up);

            if (punch != null) punch.TriggerPunch(0.32f, 0.14f);
            if (feedbackChannel != null && feedbackPalette != null && feedbackPalette.onPlayerDash != null)
            {
                feedbackChannel.Play(feedbackPalette.onPlayerDash, transform.position, transform);
            }
        }

        private void HandleAttackPerformed(InputAction.CallbackContext ctx)
        {
            if (InputBlocked || attackCooldownTimer > 0f || dashTimer > 0f) return;

            Vector3 desiredDir = ComputeWorldMoveDirection(moveAction.ReadValue<Vector2>());
            attackDirection = desiredDir.sqrMagnitude > 0.01f ? desiredDir : transform.forward;
            attackDirection.y = 0f;
            if (attackDirection.sqrMagnitude < 0.001f) attackDirection = Vector3.forward;
            attackDirection.Normalize();

            attackTimer = attackDuration;
            attackCooldownTimer = attackCooldown;
            transform.rotation = Quaternion.LookRotation(attackDirection, Vector3.up);

            if (punch != null) punch.TriggerPunch(0.28f, 0.12f);
            if (feedbackChannel != null && feedbackPalette != null && feedbackPalette.onPlayerAttack != null)
            {
                feedbackChannel.Play(feedbackPalette.onPlayerAttack, transform.position + attackDirection * 0.85f + Vector3.up * 0.6f, null);
            }

            PerformMeleeHitCheck();
        }

        private Vector3 MeleeCenter(Vector3 direction) =>
            transform.position + direction * (attackRange * 0.65f) + Vector3.up * 0.7f;

#if UNITY_EDITOR
        public (Vector3 Center, float Radius) GetMeleeGizmo()
        {
            Vector3 direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            direction = direction.sqrMagnitude < 0.001f ? Vector3.forward : direction.normalized;
            return (MeleeCenter(direction), attackRadius);
        }
#endif

        private void PerformMeleeHitCheck()
        {
            Vector3 center = MeleeCenter(attackDirection);
            int count = Physics.OverlapSphereNonAlloc(center, attackRadius, hitBuffer, ~0, QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                Collider col = hitBuffer[i];
                if (col == null) continue;

                HotspotRuntimeBinding target = col.GetComponentInParent<HotspotRuntimeBinding>();
                if (target == null || target == selfBinding || target.Definition == null) continue;

                if (target.Definition.Kind == HotspotKind.Enemy || target.Definition.Kind == HotspotKind.Boss)
                {
                    if (target.CurrentHealth <= 0) continue;
                    bool defeated = target.ApplyDamage(baseAttackDamage);
                    if (!defeated && feedbackChannel != null && feedbackPalette != null && feedbackPalette.onEnemyHit != null)
                    {
                        feedbackChannel.Play(feedbackPalette.onEnemyHit, target.transform.position + Vector3.up * 0.7f, target.transform);
                    }
                }
            }
        }

        private void HandleInteractPerformed(InputAction.CallbackContext ctx)
        {
            if (InputBlocked || activeHotspots == null) return;

            HotspotRuntimeBinding bestTarget = null;
            float bestDistSq = float.MaxValue;
            Vector3 pos = transform.position;
            var items = activeHotspots.Items;

            for (int i = 0; i < items.Count; i++)
            {
                HotspotRuntimeBinding item = items[i];
                if (item == null || item == selfBinding) continue;

                HotspotTriggerSensor sensor = item.GetComponent<HotspotTriggerSensor>();
                if (sensor == null || sensor.Mode != HotspotSensorMode.InteractPrompt || !sensor.PlayerInRange) continue;

                float distSq = (item.transform.position - pos).sqrMagnitude;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestTarget = item;
                }
            }

            if (bestTarget != null)
            {
                bestTarget.Activate();
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (InputBlocked || contactCooldown > 0f || dashTimer > 0f || selfBinding == null) return;
            var opponent = hit.collider.GetComponentInParent<HotspotRuntimeBinding>();
            GameManager manager = selfBinding.Manager;
            if (opponent == null || opponent.CurrentHealth <= 0 || manager == null) return;

            int damage = opponent.Definition switch
            {
                EnemyDefinition enemy => enemy.contactDamage,
                BossDefinition boss => boss.contactDamage,
                _ => 0
            };
            if (manager.TryDamagePrototypePlayer(damage, transform))
                contactCooldown = 0.75f;
        }

        private void Update()
        {
            if (InputBlocked) return;
            float dt = Time.deltaTime;
            if (contactCooldown > 0f) contactCooldown -= dt;
            if (dashCooldownTimer > 0f) dashCooldownTimer -= dt;
            if (attackCooldownTimer > 0f) attackCooldownTimer -= dt;

            moveInput = moveAction.ReadValue<Vector2>();
            Vector3 desiredDirection = ComputeWorldMoveDirection(moveInput);

            if (dashTimer > 0f)
            {
                dashTimer -= dt;
                planarVelocity = dashDirection * dashSpeed;
            }
            else if (attackTimer > 0f)
            {
                attackTimer -= dt;
                planarVelocity = attackDirection * attackLungeSpeed;
            }
            else
            {
                Vector3 targetVelocity = desiredDirection * baseMoveSpeed;
                float rate = desiredDirection.sqrMagnitude > 0.01f ? acceleration : deceleration;
                planarVelocity = Vector3.MoveTowards(planarVelocity, targetVelocity, rate * dt);

                if (desiredDirection.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(desiredDirection, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * dt);
                }
            }

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
            else
            {
                verticalVelocity += gravity * dt;
            }

            Vector3 motion = new Vector3(planarVelocity.x, verticalVelocity, planarVelocity.z);
            controller.Move(motion * dt);
        }

        private Vector3 ComputeWorldMoveDirection(Vector2 input)
        {
            if (input.sqrMagnitude < 0.001f) return Vector3.zero;
            if (mainCamera == null) mainCamera = Camera.main;

            Vector3 forward;
            Vector3 right;
            if (mainCamera != null)
            {
                forward = mainCamera.transform.forward;
                forward.y = 0f;
                forward.Normalize();
                right = mainCamera.transform.right;
                right.y = 0f;
                right.Normalize();
            }
            else
            {
                forward = Vector3.forward;
                right = Vector3.right;
            }

            Vector3 dir = forward * input.y + right * input.x;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            return dir;
        }
    }
}
