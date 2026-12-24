using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.AI
{
    [RequireComponent(typeof(NpcBrain))]
    [RequireComponent(typeof(PerceptionSensor))]
    [RequireComponent(typeof(Damageable))]
    public class PoliceAI : MonoBehaviour
    {
        [SerializeField] private float arrestDistance = 1.9f;
        [SerializeField] private float batonDamage = 14f;
        [SerializeField] private float attackCooldown = 1.2f;
        [SerializeField] private float barkCooldown = 18f;

        private NpcBrain _brain;
        private PerceptionSensor _sensor;
        private Damageable _damageable;
        private Transform _player;
        private PlayerKoHandler _playerKo;
        private SurvivalRuntime _playerSurvival;
        private PlayerRecognitionState _recognition;
        private float _attackTimer;
        private float _barkTimer;

        public PoliceBrainState Logic { get; } = new PoliceBrainState();

        private void Awake()
        {
            EnsureReferences();
            _sensor.OnCrimeDetected += HandleCrimeDetected;
            _damageable.OnDamaged += HandleDamaged;
            _recognition = ResolveRecognition();
        }

        private void Start()
        {
            var playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null)
            {
                _player = playerObj.transform;
                _playerKo = playerObj.GetComponent<PlayerKoHandler>();
                _playerSurvival = playerObj.GetComponent<SurvivalRuntime>();
            }
        }

        private void OnDestroy()
        {
            if (_sensor != null) _sensor.OnCrimeDetected -= HandleCrimeDetected;
            if (_damageable != null) _damageable.OnDamaged -= HandleDamaged;
        }

        private void EnsureReferences()
        {
            if (_brain == null) _brain = GetComponent<NpcBrain>();
            if (_sensor == null) _sensor = GetComponent<PerceptionSensor>();
            if (_damageable == null) _damageable = GetComponent<Damageable>();
        }

        private PlayerRecognitionState ResolveRecognition()
        {
            if (_recognition != null) return _recognition;
            var system = FindFirstObjectByType<CrimeWitnessSystem>();
            if (system != null && system.Router != null) _recognition = system.Router.RecognitionState;
            return _recognition;
        }

        public void ConfigureForSetup(Transform playerTransform, PlayerRecognitionState recognition = null)
        {
            EnsureReferences();
            _player = playerTransform;
            if (recognition != null) _recognition = recognition;
        }

        private void HandleCrimeDetected(CrimeCommittedEvent evt)
        {
            if (_damageable.State.IsKnockedOut || _damageable.State.IsStunned) return;
            Logic.RegisterCrime(evt.CrimeType);
            _brain.SetState(Logic.State);
            EventBus.Publish(new PoliceAlertChangedEvent(true, Logic.WantedLevel, false));
            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", "bark_police_chase", 2.2f));
        }

        private void HandleDamaged(float amount, string attackerId)
        {
            if (attackerId == "Player" && !_damageable.State.IsKnockedOut)
            {
                Logic.RegisterCrime(CrimeType.PoliceAssault);
                _brain.SetState(Logic.State);
                EventBus.Publish(new PoliceAlertChangedEvent(true, Logic.WantedLevel, false));
            }
        }

        private void Update()
        {
            TickPerception(Time.deltaTime);
        }

        public void TickPerception(float deltaTime)
        {
            EnsureReferences();
            if (_damageable == null || _brain == null) return;
            if (_damageable.State.IsKnockedOut)
            {
                _brain.SetState(NpcBrainState.KnockedOut);
                return;
            }
            if (_damageable.State.IsStunned) return;

            if (_attackTimer > 0f) _attackTimer -= deltaTime;
            if (_barkTimer > 0f) _barkTimer -= deltaTime;

            if (_player == null)
            {
                _brain.TickPatrol();
                return;
            }

            float dist = Vector3.Distance(transform.position, _player.position);
            bool canSee = _sensor != null && _sensor.CanSeePoint(_player.position, _sensor.VisionRange);

            var recognition = ResolveRecognition();
            if (canSee && recognition != null && recognition.WantedStars > 0 &&
                !Logic.IsFriskActive &&
                Logic.State != NpcBrainState.Chase &&
                Logic.State != NpcBrainState.InvestigateCrime)
            {
                Logic.RegisterCrime(CrimeType.CarTheft);
                _brain.SetState(Logic.State);
                EventBus.Publish(new PoliceAlertChangedEvent(true, Logic.WantedLevel, false));
            }

            if (Logic.IsFriskActive)
            {
                bool stayedStill = dist < 3.2f;
                bool hasContraband = _playerSurvival != null && _playerSurvival.Inventory != null && _playerSurvival.Inventory.CountIllegalItems() > 0;
                FriskOutcome outcome = Logic.TickFrisk(deltaTime, stayedStill, hasContraband);
                if (outcome == FriskOutcome.ContrabandArrest)
                {
                    TriggerArrest(ArrestReason.FriskContraband, CrimeType.IllegalPossession);
                }
                else if (outcome == FriskOutcome.FledChase)
                {
                    EventBus.Publish(new PoliceAlertChangedEvent(true, Logic.WantedLevel, false));
                }
                return;
            }

            if (Logic.State == NpcBrainState.Chase || Logic.State == NpcBrainState.InvestigateCrime)
            {
                Logic.TickSearch(deltaTime, canSee);
                _brain.SetState(Logic.State);
                if (Logic.WantedLevel == 0)
                {
                    EventBus.Publish(new PoliceAlertChangedEvent(false, 0, false));
                    return;
                }

                EventBus.Publish(new PoliceAlertChangedEvent(true, Logic.WantedLevel, Logic.State == NpcBrainState.InvestigateCrime));
                if (Logic.State == NpcBrainState.Chase)
                {
                    _brain.MoveTowards(_player.position, 1.15f);
                    if (dist <= arrestDistance && _attackTimer <= 0f)
                    {
                        _attackTimer = attackCooldown;
                        if (_playerKo != null)
                        {
                            var ko = _playerKo.ApplyIncomingDamage(batonDamage, fromPolice: true, _brain.NpcId);
                            if (ko.HandledByPolice) Logic.ClearAlert();
                        }
                    }
                }
                return;
            }

            _brain.TickPatrol();
            if (dist < 4.5f && _barkTimer <= 0f)
            {
                _barkTimer = barkCooldown;
                EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", "bark_police_move", 2.2f));
            }
        }

        private void TriggerArrest(ArrestReason reason, CrimeType crimeType)
        {
            if (_playerKo != null)
            {
                _playerKo.ApplyIncomingDamage(999f, fromPolice: true, _brain.NpcId);
            }
            Logic.ClearAlert();
            EventBus.Publish(new PoliceAlertChangedEvent(false, 0, false));
        }
    }
}
