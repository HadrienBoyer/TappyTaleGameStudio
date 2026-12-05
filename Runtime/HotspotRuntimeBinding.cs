using TappyTale.GameEditor.Data;
using UnityEngine;
using UnityEngine.Events;

namespace TappyTale.Runtime
{
    public sealed class HotspotRuntimeBinding : MonoBehaviour
    {
        private IHotspotRuntimeOwner owner;
        private HotspotDefinition definition;
        private HotspotPlacement placement;
        private HotspotRuntimeSet runtimeSet;
        private bool activated;
        private int maxHealth;
        private int currentHealth;

        [Tooltip("Optional dialogue camera target, such as an NPC’s face. Defaults to this hotspot.")]
        [SerializeField] private Transform dialogueFocus;
        public Transform DialogueFocus => dialogueFocus != null ? dialogueFocus : transform;

        [SerializeField] private UnityEvent onActivated;

        public HotspotDefinition Definition => definition;
        public HotspotPlacement Placement => placement;
        public bool IsActivated => activated;
        public int MaxHealth => maxHealth;
        public int CurrentHealth => currentHealth;
        internal GameManager Manager => owner as GameManager;

        public string DisplayLabel =>
            placement != null && !string.IsNullOrEmpty(placement.overrideLabel)
                ? placement.overrideLabel
                : (definition != null ? definition.displayName : name);

        public void Initialize(IHotspotRuntimeOwner runtimeOwner, HotspotDefinition hotspot, HotspotPlacement hotspotPlacement = null, HotspotRuntimeSet set = null)
        {
            UnregisterFromSet();
            owner = runtimeOwner;
            definition = hotspot;
            placement = hotspotPlacement;
            runtimeSet = set;
            activated = false;

            if (hotspot is PlayerDefinition p)
            {
                maxHealth = Mathf.Max(1, p.maxHealth);
            }
            else if (hotspot is EnemyDefinition e)
            {
                maxHealth = Mathf.Max(1, e.maxHealth);
            }
            else if (hotspot is BossDefinition b)
            {
                maxHealth = Mathf.Max(1, b.maxHealth);
            }
            else
            {
                maxHealth = 1;
            }
            currentHealth = maxHealth;

            if (runtimeSet != null && isActiveAndEnabled)
            {
                runtimeSet.Add(this);
            }
        }

        internal void SetPlacement(HotspotPlacement value)
        {
            placement = value;
        }

        private void OnEnable()
        {
            if (runtimeSet != null)
            {
                runtimeSet.Add(this);
            }
        }

        private void OnDisable()
        {
            UnregisterFromSet();
        }

        private void OnDestroy()
        {
            UnregisterFromSet();
        }

        private void UnregisterFromSet()
        {
            if (runtimeSet != null)
            {
                runtimeSet.Remove(this);
            }
        }

        public bool Activate()
        {
            if (owner == null || definition == null) return false;

            bool isOneShot =
                (definition is TriggerDefinition t && t.oneShot) ||
                (definition is InteractableDefinition i && i.oneShot) ||
                (definition is PickableDefinition);

            if (activated && isOneShot) return false;

            bool succeeded = owner.TryActivateHotspot(this);
            if (succeeded)
            {
                activated = true;
                onActivated?.Invoke();
            }
            return succeeded;
        }

        public bool ApplyDamage(int amount)
        {
            if (amount <= 0 || currentHealth <= 0) return false;
            if (definition == null) return false;
            if (definition.Kind != HotspotKind.Enemy && definition.Kind != HotspotKind.Boss) return false;

            int applied = Mathf.Min(currentHealth, amount);
            currentHealth -= applied;
            GameManager manager = Manager;
            if (manager != null && manager.FeedbackChannel != null)
                manager.FeedbackChannel.SpawnNumber(-applied, transform, color: new Color(1f, 0.54f, 0.41f));
            if (currentHealth == 0 && owner != null)
            {
                owner.NotifyHotspotDefeated(this);
                return true;
            }
            return false;
        }
    }
}
