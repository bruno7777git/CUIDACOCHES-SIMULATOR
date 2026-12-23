using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.AI
{
    [RequireComponent(typeof(NpcBrain))]
    [RequireComponent(typeof(Damageable))]
    public class CuidacochesAI : MonoBehaviour, IInteractable
    {
        [SerializeField] private int initialRelationshipScore = 0;
        [SerializeField] private StreetZone defendedZone;
        [SerializeField] private float meleeDamage = 9f;
        [SerializeField] private float attackCooldown = 1.15f;

        private NpcBrain _brain;
        private Damageable _damageable;
        private Transform _player;
        private PlayerKoHandler _playerKo;
        private float _attackTimer;

        public CuidacochesBrainState Logic { get; private set; }
        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_share_vice";
        public string KeyHint => "E";
        public bool CanInteract => _damageable != null && !_damageable.State.IsKnockedOut && Logic != null && Logic.RelationTier != CuidacochesRelationTier.Rival && !Logic.IsInCombat;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_brain == null) _brain = GetComponent<NpcBrain>();
            if (_damageable == null) _damageable = GetComponent<Damageable>();
            if (Logic == null)
            {
                int score = _brain != null && _brain.Archetype != null ? _brain.Archetype.InitialRelationshipScore : initialRelationshipScore;
                Logic = new CuidacochesBrainState(_brain != null ? _brain.NpcId : gameObject.name, score);
                if (_damageable != null)
                {
                    _damageable.OnDamaged += HandleDamaged;
                    _damageable.OnKnockedOut += HandleKnockedOut;
                }
            }
        }

        private void Start()
        {
            var playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null)
            {
                _player = playerObj.transform;
                _playerKo = playerObj.GetComponent<PlayerKoHandler>();
            }
        }

        private void OnDestroy()
        {
            if (_damageable != null)
            {
                _damageable.OnDamaged -= HandleDamaged;
                _damageable.OnKnockedOut -= HandleKnockedOut;
            }
        }

        public void Configure(int relationScore, StreetZone zone = null)
        {
            EnsureInitialized();
            initialRelationshipScore = relationScore;
            defendedZone = zone;
            if (Logic == null) Logic = new CuidacochesBrainState(_brain != null ? _brain.NpcId : gameObject.name, relationScore);
            else Logic.SetRelationshipScoreRaw(relationScore);
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract) return;
            if (Logic.TryShareVice(20))
            {
                EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", "bark_friend_share", 2.4f));
            }
        }

        private void HandleDamaged(float amount, string attackerId)
        {
            if (Logic == null) EnsureInitialized();
            if (Logic == null) return;
            if (attackerId == "Player")
            {
                Logic.OnPlayerAttacked();
                EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", "bark_rival_warning", 2.2f));
            }
        }

        private void HandleKnockedOut(string attackerId)
        {
            if (Logic == null) EnsureInitialized();
            if (_brain != null) _brain.SetState(NpcBrainState.KnockedOut);
            if (Logic == null) return;
            Logic.SetInCombat(false);
            if (attackerId == "Player" && defendedZone != null && defendedZone.OwnerId != "Player")
            {
                Logic.TryTransferZoneOwnership(defendedZone, "Player");
            }
        }

        private void Update()
        {
            EnsureInitialized();
            if (_damageable == null || Logic == null) return;
            if (_damageable.State.IsKnockedOut) return;
            if (_damageable.State.IsStunned) return;
            if (_attackTimer > 0f) _attackTimer -= Time.deltaTime;

            if (Logic.IsInCombat && Logic.RelationTier == CuidacochesRelationTier.Rival && _player != null)
            {
                _brain.SetState(NpcBrainState.Combat);
                float dist = Vector3.Distance(transform.position, _player.position);
                if (dist > 1.8f)
                {
                    _brain.MoveTowards(_player.position, 1.0f);
                }
                else if (_attackTimer <= 0f)
                {
                    _attackTimer = attackCooldown;
                    if (_playerKo != null)
                    {
                        _playerKo.ApplyIncomingDamage(meleeDamage, fromPolice: false, _brain.NpcId);
                    }
                }
                return;
            }

            _brain.TickPatrol();
        }
    }
}
