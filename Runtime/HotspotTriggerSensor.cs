using TappyTale.GameEditor.Data;
using UnityEngine;

namespace TappyTale.Runtime
{
    public enum HotspotSensorMode
    {
        AutoEnter,
        InteractPrompt
    }

    /// <summary>
    /// Automatically bridges physics trigger overlap with HotspotRuntimeBinding activation
    /// and player interaction prompts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HotspotTriggerSensor : MonoBehaviour
    {
        [SerializeField] private HotspotSensorMode mode = HotspotSensorMode.AutoEnter;
        [SerializeField] private float defaultTriggerRadius = 1.15f;

        private HotspotRuntimeBinding binding;
        private bool playerInRange;

        public HotspotSensorMode Mode => mode;
        public HotspotRuntimeBinding Binding => binding;
        public bool PlayerInRange => playerInRange;

        public void Configure(HotspotRuntimeBinding runtimeBinding, HotspotSensorMode sensorMode, float radius)
        {
            binding = runtimeBinding;
            mode = sensorMode;
            defaultTriggerRadius = Mathf.Max(0.45f, radius);
            EnsureTriggerCollider();
        }

        private void Awake()
        {
            if (binding == null)
            {
                binding = GetComponent<HotspotRuntimeBinding>();
            }
        }

        private void EnsureTriggerCollider()
        {
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null && colliders[i].isTrigger)
                {
                    return;
                }
            }

            SphereCollider trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = defaultTriggerRadius;
            trigger.center = new Vector3(0f, 0.5f, 0f);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (binding == null || other == null) return;
            if (!IsPlayerCollider(other)) return;

            playerInRange = true;

            if (mode == HotspotSensorMode.AutoEnter)
            {
                binding.Activate();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other == null) return;
            if (!IsPlayerCollider(other)) return;

            playerInRange = false;
        }

        private static bool IsPlayerCollider(Collider other)
        {
            HotspotRuntimeBinding otherBinding = other.GetComponentInParent<HotspotRuntimeBinding>();
            if (otherBinding != null && otherBinding.Definition != null && otherBinding.Definition.Kind == HotspotKind.Player)
            {
                return true;
            }
            return other.CompareTag("Player");
        }
    }
}
