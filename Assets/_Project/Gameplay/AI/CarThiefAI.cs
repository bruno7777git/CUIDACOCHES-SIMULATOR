using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.AI
{
    /// <summary>
    /// NPC car thief: begins a timed robbery on a cared car and switches to combat when struck.
    /// </summary>
    [RequireComponent(typeof(NpcBrain))]
    public class CarThiefAI : MonoBehaviour
    {
        [SerializeField] private float robDurationSeconds = 12f;
        [SerializeField] private float meleeDamage = 8f;

        private NpcBrain _brain;
        private Damageable _damageable;
        private CarTheftDefenseSystem _system;
        private WalletSystem _wallet;
        private CarAIController _targetCar;
        private StreetZone _targetZone;
        private bool _initialized;
        private float _attackTimer;
        private Transform _player;
        private PlayerKoHandler _playerKo;
        private MeleeCombatController _playerCombat;

        public bool IsActivelyRobbing { get; private set; }
        public bool IsDefenseTarget { get; private set; }
        public CarAIController TargetCar => _targetCar;
        public StreetZone TargetZone => _targetZone;
        public float RobDurationSeconds => Mathf.Clamp(robDurationSeconds, 10f, 14f);

        public void Configure(CarTheftDefenseSystem system, WalletSystem wallet = null, float durationSeconds = 12f)
        {
            _system = system;
            _wallet = wallet;
            robDurationSeconds = Mathf.Clamp(durationSeconds, 10f, 14f);
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_brain == null) _brain = GetComponent<NpcBrain>();
            if (_damageable == null) _damageable = GetComponent<Damageable>();
            if (_initialized) return;
            _initialized = true;
            if (_damageable != null)
            {
                _damageable.OnDamaged += HandleDamaged;
                _damageable.OnKnockedOut += HandleKnockedOut;
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<CarTheftAttemptResolvedEvent>(HandleTheftResolved);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CarTheftAttemptResolvedEvent>(HandleTheftResolved);
        }

        private void Start()
        {
            var playerObject = GameObject.FindWithTag("Player");
            if (playerObject != null)
            {
                _player = playerObject.transform;
                _playerKo = playerObject.GetComponent<PlayerKoHandler>();
                _playerCombat = playerObject.GetComponent<MeleeCombatController>();
            }
        }

        private void HandleTheftResolved(CarTheftAttemptResolvedEvent evt)
        {
            if (_targetCar != null && evt.CarId == _targetCar.CarId)
            {
                IsActivelyRobbing = false;
                if (evt.PreventedByWorker || !evt.PreventedByPlayer)
                {
                    IsDefenseTarget = false;
                    if (_brain != null) _brain.SetState(NpcBrainState.Flee);
                }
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

        public bool BeginRobbery(CarAIController car, StreetZone zone, CarTheftDefenseSystem system = null)
        {
            EnsureInitialized();
            if (car == null || zone == null) return false;
            _targetCar = car;
            _targetZone = zone;
            if (system != null) _system = system;
            if (_system == null) _system = FindFirstObjectByType<CarTheftDefenseSystem>();

            bool started;
            if (_system != null)
            {
                started = _system.StartTheftAttempt(car, zone, robDurationSeconds);
            }
            else
            {
                float duration = Mathf.Clamp(robDurationSeconds, 10f, 14f);
                car.IsUnderTheftAttack = true;
                EventBus.Publish(new CarTheftAttemptStartedEvent(car.CarId, zone.ZoneId, car.transform.position, duration));
                started = true;
            }
            IsActivelyRobbing = started;
            if (started) IsDefenseTarget = true;
            if (_brain != null) _brain.SetState(NpcBrainState.WorkStreet);
            return started;
        }

        private void HandleDamaged(float amount, string attackerId)
        {
            if (!IsActivelyRobbing) return;
            IsActivelyRobbing = false;
            if (_system != null && _targetCar != null)
            {
                _system.InterruptByPlayer(_targetCar.CarId, _wallet);
            }
            else if (_targetCar != null)
            {
                _targetCar.IsUnderTheftAttack = false;
            }
            if (_brain != null) _brain.SetState(NpcBrainState.Combat);
        }

        private void HandleKnockedOut(string attackerId)
        {
            IsActivelyRobbing = false;
            IsDefenseTarget = false;
            if (_brain != null) _brain.SetState(NpcBrainState.KnockedOut);
        }

        private void Update()
        {
            EnsureInitialized();
            if (_damageable != null && (_damageable.State.IsKnockedOut || _damageable.State.IsStunned)) return;
            if (_attackTimer > 0f) _attackTimer -= Time.deltaTime;
            if (_brain == null) return;

            if (IsActivelyRobbing)
            {
                if (_targetCar == null) return;
                float distToCar = Vector3.Distance(transform.position, _targetCar.transform.position);
                if (distToCar > 1.8f)
                {
                    _brain.MoveTowards(_targetCar.transform.position, 1.0f);
                }
                return;
            }

            if (_brain.CurrentState == NpcBrainState.Combat && _player != null)
            {
                float dist = Vector3.Distance(transform.position, _player.position);
                if (dist > 1.8f)
                {
                    _brain.MoveTowards(_player.position, 1.05f);
                }
                else if (_attackTimer <= 0f && _playerKo != null)
                {
                    _attackTimer = 1.2f;
                    bool blocking = _playerCombat != null && _playerCombat.IsBlocking;
                    _playerKo.ApplyIncomingDamage(meleeDamage, fromPolice: false, _brain.NpcId, isBlocking: blocking);
                }
            }
        }
    }
}
