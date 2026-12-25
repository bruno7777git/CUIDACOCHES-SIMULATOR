using System;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Combat
{
    public class Damageable : MonoBehaviour
    {
        [SerializeField] private string npcId;
        [SerializeField] private NpcRole role = NpcRole.Pedestrian;
        [SerializeField] private float maxHealth = 60f;
        [SerializeField] private ShopInteractable linkedShop;

        private DamageableState _state;
        private Quaternion _standingRotation;
        private bool _hasStandingRotation;

        public DamageableState State
        {
            get
            {
                if (_state == null) _state = new DamageableState(maxHealth);
                return _state;
            }
        }

        public NpcRole Role => role;
        public bool IsBlocking { get; set; }
        public string EntityId => !string.IsNullOrEmpty(npcId) ? npcId : gameObject.name;

        public event Action<float, string> OnDamaged;
        public event Action<string> OnKnockedOut;

        private void Awake()
        {
            _state = new DamageableState(maxHealth);
            _standingRotation = transform.rotation;
            _hasStandingRotation = true;
            if (linkedShop == null) linkedShop = GetComponent<ShopInteractable>();
        }

        private void Update()
        {
            State.Tick(Time.deltaTime);
        }

        public void Configure(string id, NpcRole npcRole, float hp, ShopInteractable shop = null)
        {
            npcId = id;
            role = npcRole;
            maxHealth = Mathf.Max(1f, hp);
            _state = new DamageableState(maxHealth);
            if (shop != null) linkedShop = shop;
        }

        public bool TakeDamage(float rawAmount, string attackerId, Vector3 knockbackDir, float knockbackForce, float stunSeconds = 0f, bool ignoreBlockReduction = false)
        {
            if (State.IsKnockedOut) return false;

            if (stunSeconds > 0f)
            {
                State.ApplyStun(stunSeconds);
            }

            bool knockedOutNow = State.ApplyDamage(rawAmount, !ignoreBlockReduction && IsBlocking, out float applied);
            if (knockbackForce > 0f && knockbackDir.sqrMagnitude > 0.001f)
            {
                Vector3 flat = new Vector3(knockbackDir.x, 0f, knockbackDir.z).normalized;
                transform.position += flat * Mathf.Min(1.2f, knockbackForce * 0.14f);
            }

            EventBus.Publish(new NpcDamagedEvent(EntityId, role, applied, knockedOutNow, attackerId ?? "Unknown"));
            OnDamaged?.Invoke(applied, attackerId ?? "Unknown");

            if (role == NpcRole.Shopkeeper && linkedShop != null)
            {
                linkedShop.CloseTemporarily();
                EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", "bark_shop_attacked", 2.8f));
            }

            if (knockedOutNow)
            {
                ApplyKoVisual(true);
                OnKnockedOut?.Invoke(attackerId ?? "Unknown");
            }

            return knockedOutNow;
        }

        public void Revive(float healthRatio01 = 1f)
        {
            State.ResetHealth(healthRatio01);
            ApplyKoVisual(false);
        }

        private void ApplyKoVisual(bool knockedOut)
        {
            if (!_hasStandingRotation)
            {
                _standingRotation = transform.rotation;
                _hasStandingRotation = true;
            }
            transform.rotation = knockedOut
                ? _standingRotation * Quaternion.Euler(85f, 0f, 0f)
                : _standingRotation;
        }
    }
}
