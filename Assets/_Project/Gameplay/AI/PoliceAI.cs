using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.AI
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    [RequireComponent(typeof(NpcBrain))]
    [RequireComponent(typeof(PerceptionSensor))]
    [RequireComponent(typeof(Damageable))]
    public class PoliceAI : MonoBehaviour
    {
        private static float _globalLastHarassTime = -9999f;
        private static int _lastIllegalParkPenaltyFrame = -1;
        private static string _lastIllegalParkPenaltyZone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _globalLastHarassTime = -9999f;
            _lastIllegalParkPenaltyFrame = -1;
            _lastIllegalParkPenaltyZone = null;
        }

        public static void ResetGlobalHarassCooldownForTest()
        {
            _globalLastHarassTime = -9999f;
            _lastIllegalParkPenaltyFrame = -1;
            _lastIllegalParkPenaltyZone = null;
        }

        [SerializeField] private float arrestDistance = 1.9f;
        [SerializeField] private float batonDamage = 14f;
        [SerializeField] private float attackCooldown = 1.2f;
        [SerializeField] private float barkCooldown = 18f;
        [SerializeField] private float friskTriggerDistance = 4.2f;
        [SerializeField] private float illegalParkWitnessRange = 26f;

        private NpcBrain _brain;
        private PerceptionSensor _sensor;
        private Damageable _damageable;
        private Transform _player;
        private PlayerKoHandler _playerKo;
        private MeleeCombatController _playerCombat;
        private SurvivalRuntime _playerSurvival;
        private PlayerRecognitionState _recognition;
        private float _attackTimer;
        private float _barkTimer;
        private Vector3 _lastKnownPlayerPos;
        private bool _hasLastKnownPlayerPos;
        private bool _lastPublishedAlerted;
        private int _lastPublishedWanted;
        private bool _lastPublishedSearching;
        private bool _eventsSubscribed;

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
                _playerCombat = playerObj.GetComponent<MeleeCombatController>();
                _playerSurvival = playerObj.GetComponent<SurvivalRuntime>();
            }
        }

        private void SubscribeEvents()
        {
            if (_eventsSubscribed) return;
            _eventsSubscribed = true;
            EventBus.Subscribe<ParkingCompletedEvent>(HandleParkingCompleted);
        }

        private void UnsubscribeEvents()
        {
            if (!_eventsSubscribed) return;
            _eventsSubscribed = false;
            EventBus.Unsubscribe<ParkingCompletedEvent>(HandleParkingCompleted);
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            if (_sensor != null) _sensor.OnCrimeDetected -= HandleCrimeDetected;
            if (_damageable != null) _damageable.OnDamaged -= HandleDamaged;
            UnsubscribeEvents();
        }

        private void HandleParkingCompleted(ParkingCompletedEvent evt)
        {
            if (!evt.IsIllegalZone) return;
            EnsureReferences();
            if (_damageable == null || _damageable.State.IsKnockedOut || _damageable.State.IsStunned) return;

            if (_lastIllegalParkPenaltyFrame != Time.frameCount || _lastIllegalParkPenaltyZone != evt.ZoneId)
            {
                _lastIllegalParkPenaltyFrame = Time.frameCount;
                _lastIllegalParkPenaltyZone = evt.ZoneId;
                var zones = FindObjectsByType<Cuidacoches.Gameplay.Parking.StreetZone>();
                for (int i = 0; i < zones.Length; i++)
                {
                    if (zones[i] != null && zones[i].ZoneId == evt.ZoneId)
                    {
                        zones[i].AddReputation(-5f);
                        break;
                    }
                }
            }

            if (_player == null) return;
            float dist = Vector3.Distance(transform.position, _player.position);
            if (dist <= illegalParkWitnessRange)
            {
                Logic.RegisterCrime(CrimeType.PublicIndecency);
                _brain.SetState(Logic.State);
                _lastKnownPlayerPos = _player.position;
                _hasLastKnownPlayerPos = true;
                PublishAlertIfChanged(true, Logic.WantedLevel, false);
                EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", "bark_police_chase", 2.4f));
            }
        }

        public bool TryTriggerPatrolFrisk(float nowSeconds)
        {
            EnsureReferences();
            if (_damageable == null || _damageable.State.IsKnockedOut || _damageable.State.IsStunned) return false;
            if (nowSeconds - _globalLastHarassTime < PoliceBrainState.MinHarassCooldownSeconds) return false;

            float health = _playerSurvival != null && _playerSurvival.Survival != null ? _playerSurvival.Survival.Health : 100f;
            bool started = Logic.TryTriggerHarass(nowSeconds, health, justReleasedFromJail: false, startFrisk: true);
            if (!started) return false;

            _globalLastHarassTime = nowSeconds;
            if (_brain != null) _brain.SetState(Logic.State);
            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", "bark_police_frisk", 3.0f));
            return true;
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
            var system = FindAnyObjectByType<CrimeWitnessSystem>();
            if (system != null && system.Router != null) _recognition = system.Router.RecognitionState;
            return _recognition;
        }

        public void ConfigureForSetup(Transform playerTransform, PlayerRecognitionState recognition = null)
        {
            EnsureReferences();
            SubscribeEvents();
            _player = playerTransform;
            if (recognition != null) _recognition = recognition;
        }

        private void PublishAlertIfChanged(bool alerted, int wanted, bool searching)
        {
            if (_lastPublishedAlerted == alerted && _lastPublishedWanted == wanted && _lastPublishedSearching == searching) return;
            _lastPublishedAlerted = alerted;
            _lastPublishedWanted = wanted;
            _lastPublishedSearching = searching;
            EventBus.Publish(new PoliceAlertChangedEvent(alerted, wanted, searching));
        }

        private void HandleCrimeDetected(CrimeCommittedEvent evt)
        {
            if (_damageable.State.IsKnockedOut || _damageable.State.IsStunned) return;
            Logic.RegisterCrime(evt.CrimeType);
            _brain.SetState(Logic.State);
            _lastKnownPlayerPos = evt.Position;
            _hasLastKnownPlayerPos = true;
            PublishAlertIfChanged(true, Logic.WantedLevel, false);
            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", "bark_police_chase", 2.2f));
        }

        private void HandleDamaged(float amount, string attackerId)
        {
            if (attackerId == "Player" && !_damageable.State.IsKnockedOut)
            {
                Logic.RegisterCrime(CrimeType.PoliceAssault);
                _brain.SetState(Logic.State);
                if (_player != null)
                {
                    _lastKnownPlayerPos = _player.position;
                    _hasLastKnownPlayerPos = true;
                }
                PublishAlertIfChanged(true, Logic.WantedLevel, false);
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

            if (canSee)
            {
                _lastKnownPlayerPos = _player.position;
                _hasLastKnownPlayerPos = true;
            }

            if (Logic.State == NpcBrainState.Chase || Logic.State == NpcBrainState.InvestigateCrime)
            {
                Logic.TickSearch(deltaTime, canSee);
                _brain.SetState(Logic.State);
                if (Logic.WantedLevel == 0)
                {
                    _hasLastKnownPlayerPos = false;
                    PublishAlertIfChanged(false, 0, false);
                    return;
                }

                PublishAlertIfChanged(true, Logic.WantedLevel, Logic.State == NpcBrainState.InvestigateCrime);
                if (Logic.State == NpcBrainState.Chase)
                {
                    _brain.MoveTowards(_player.position, 1.15f, deltaTime);
                    if (dist <= arrestDistance && _attackTimer <= 0f)
                    {
                        _attackTimer = attackCooldown;
                        if (_playerKo != null)
                        {
                            bool playerBlocking = _playerCombat != null && _playerCombat.IsBlocking;
                            var ko = _playerKo.ApplyIncomingDamage(batonDamage, fromPolice: true, _brain.NpcId, isBlocking: playerBlocking);
                            if (ko.HandledByPolice)
                            {
                                Logic.ClearAlert();
                                PublishAlertIfChanged(false, 0, false);
                            }
                        }
                    }
                }
                else if (Logic.State == NpcBrainState.InvestigateCrime && _hasLastKnownPlayerPos)
                {
                    _brain.MoveTowards(_lastKnownPlayerPos, 0.85f, deltaTime);
                }
                return;
            }

            _brain.TickPatrol();
            if (canSee && dist <= friskTriggerDistance && TryTriggerPatrolFrisk(Time.time))
            {
                return;
            }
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
                _playerKo.TriggerDirectArrest(reason, crimeType, _brain.NpcId);
            }
            Logic.ClearAlert();
            PublishAlertIfChanged(false, 0, false);
        }
    }
}
