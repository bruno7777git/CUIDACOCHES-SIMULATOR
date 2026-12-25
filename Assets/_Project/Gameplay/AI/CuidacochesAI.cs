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
        private MeleeCombatController _playerCombat;
        private float _attackTimer;
        private Transform[] _idlePoints;
        private bool _ownsIdlePoints;
        private int _idleWaypointIndex;
        private float _idlePauseTimer;
        private float _idlePauseMinSeconds = 3f;
        private float _idlePauseMaxSeconds = 6f;
        private float _idleFallbackRadius = 4f;

        public CuidacochesBrainState Logic { get; private set; }
        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_share_vice";
        public string KeyHint => "E";
        public bool CanInteract => _damageable != null && !_damageable.State.IsKnockedOut && Logic != null && !Logic.IsInCombat;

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
                _playerCombat = playerObj.GetComponent<MeleeCombatController>();
            }
        }

        private void OnDestroy()
        {
            if (_damageable != null)
            {
                _damageable.OnDamaged -= HandleDamaged;
                _damageable.OnKnockedOut -= HandleKnockedOut;
            }
            if (_idlePoints != null && _ownsIdlePoints)
            {
                for (int i = 0; i < _idlePoints.Length; i++)
                {
                    if (_idlePoints[i] != null) Destroy(_idlePoints[i].gameObject);
                }
            }
            _idlePoints = null;
        }

        public void Configure(int relationScore, StreetZone zone = null)
        {
            EnsureInitialized();
            initialRelationshipScore = relationScore;
            defendedZone = zone;
            if (Logic == null) Logic = new CuidacochesBrainState(_brain != null ? _brain.NpcId : gameObject.name, relationScore);
            else Logic.SetRelationshipScoreRaw(relationScore);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerKnockedOutEvent>(HandlePlayerDown);
            EventBus.Subscribe<PlayerArrestedEvent>(HandlePlayerArrested);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerKnockedOutEvent>(HandlePlayerDown);
            EventBus.Unsubscribe<PlayerArrestedEvent>(HandlePlayerArrested);
        }

        private void HandlePlayerDown(PlayerKnockedOutEvent evt)
        {
            if (Logic != null && Logic.IsInCombat) Logic.SetInCombat(false);
        }

        private void HandlePlayerArrested(PlayerArrestedEvent evt)
        {
            if (Logic != null && Logic.IsInCombat) Logic.SetInCombat(false);
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract) return;
            var survival = interactor != null ? interactor.GetComponent<Cuidacoches.Gameplay.Survival.SurvivalRuntime>() : null;
            if (survival != null && survival.Inventory != null)
            {
                bool consumedVice = false;
                var slots = survival.Inventory.Slots;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i] != null && slots[i].Count > 0 &&
                        slots[i].Item is Cuidacoches.Data.Economy.ConsumableItemSO c &&
                        c.AddictionAxis != AddictionAxis.None)
                    {
                        survival.Inventory.RemoveAtSlot(i, 1);
                        consumedVice = true;
                        break;
                    }
                }
                if (!consumedVice && Logic.RelationTier == CuidacochesRelationTier.Rival) return;
            }
            int bonus = Cuidacoches.Gameplay.Progression.ProgressionRuntime.Instance != null &&
                        Cuidacoches.Gameplay.Progression.ProgressionRuntime.Instance.SkillTree != null
                ? Cuidacoches.Gameplay.Progression.ProgressionRuntime.Instance.SkillTree.Modifiers.SocialShareBonus
                : 0;
            if (Logic.TryShareVice(20 + bonus))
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
                        bool playerBlocking = _playerCombat != null && _playerCombat.IsBlocking;
                        _playerKo.ApplyIncomingDamage(meleeDamage, fromPolice: false, _brain.NpcId, isBlocking: playerBlocking);
                    }
                }
                return;
            }

            TickIdleWorkPatrol(Time.deltaTime);
        }

        /// <summary>
        /// Live idle routine: walks around local block waypoints and pauses in WorkStreet/Hangout
        /// states so the street NPC never freezes when out of combat.
        /// </summary>
        public void TickIdleWorkPatrol(float deltaTime)
        {
            EnsureInitialized();
            if (_brain == null || Logic == null || _damageable == null) return;
            if (deltaTime <= 0f) return;
            if (_damageable.State.IsKnockedOut || _damageable.State.IsStunned) return;
            if (Logic.IsInCombat) return;

            if (_idlePoints == null || _idlePoints.Length == 0)
            {
                if (_brain.PatrolPoints != null && _brain.PatrolPoints.Length > 0)
                {
                    _idlePoints = _brain.PatrolPoints;
                    _ownsIdlePoints = false;
                }
                else
                {
                    EnsureIdleWaypoints(transform.position, _idleFallbackRadius);
                }
            }
            if (_idlePoints == null || _idlePoints.Length == 0) return;

            NpcBrainState pauseState = Logic.RelationTier == CuidacochesRelationTier.Friend
                ? NpcBrainState.Hangout
                : NpcBrainState.WorkStreet;

            if (_idlePauseTimer > 0f)
            {
                _idlePauseTimer -= deltaTime;
                _brain.SetState(pauseState);
                return;
            }

            Transform target = _idlePoints[_idleWaypointIndex % _idlePoints.Length];
            if (target == null)
            {
                _idleWaypointIndex = (_idleWaypointIndex + 1) % _idlePoints.Length;
                return;
            }

            _brain.SetState(NpcBrainState.Patrol);
            _brain.MoveTowards(target.position, 0.75f, deltaTime);

            Vector3 delta = target.position - transform.position;
            delta.y = 0f;
            if (delta.magnitude <= 0.6f)
            {
                _idleWaypointIndex = (_idleWaypointIndex + 1) % _idlePoints.Length;
                _idlePauseTimer = Random.Range(_idlePauseMinSeconds, _idlePauseMaxSeconds);
                _brain.SetState(pauseState);
            }
        }

        private void EnsureIdleWaypoints(Vector3 origin, float radius)
        {
            float r = Mathf.Max(1f, radius);
            Vector3[] offsets =
            {
                new Vector3(r, 0f, 0f),
                new Vector3(0f, 0f, r),
                new Vector3(-r, 0f, 0f),
                new Vector3(0f, 0f, -r)
            };
            _idlePoints = new Transform[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                var go = new GameObject($"CuidacochesWaypoint_{i}");
                go.transform.position = origin + offsets[i];
                _idlePoints[i] = go.transform;
            }
            _ownsIdlePoints = true;
        }
    }
}
