using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.AI
{
    public enum FriskOutcome
    {
        InProgress,
        CleanReleased,
        ContrabandArrest,
        FledChase
    }

    public sealed class PoliceBrainState
    {
        public const float MinHarassCooldownSeconds = 480f; // 8 minutos reales
        public const float FriskDurationSeconds = 3.0f;
        public const float SearchClearSeconds = 25.0f;

        private float _lastHarassTime = -9999f;
        private float _friskElapsed;
        private float _searchLostSightElapsed;

        public NpcBrainState State { get; private set; } = NpcBrainState.Patrol;
        public int WantedLevel { get; private set; }
        public bool IsFriskActive { get; private set; }
        public bool ReinforcementsRequested { get; private set; }
        public float FriskProgress01 => IsFriskActive ? Mathf.Clamp01(_friskElapsed / FriskDurationSeconds) : 0f;

        public bool TryTriggerHarass(float nowSeconds, float playerHealth, bool justReleasedFromJail, bool startFrisk)
        {
            if (State == NpcBrainState.Chase || State == NpcBrainState.Combat || State == NpcBrainState.KnockedOut) return false;
            if (justReleasedFromJail || playerHealth < 25f) return false;
            if (nowSeconds - _lastHarassTime < MinHarassCooldownSeconds) return false;

            _lastHarassTime = nowSeconds;
            State = NpcBrainState.ReactToPlayer;
            IsFriskActive = startFrisk;
            _friskElapsed = 0f;
            return true;
        }

        public FriskOutcome TickFrisk(float deltaTime, bool playerStayedStill, bool hasContraband)
        {
            if (!IsFriskActive) return FriskOutcome.CleanReleased;

            if (!playerStayedStill)
            {
                IsFriskActive = false;
                State = NpcBrainState.Chase;
                WantedLevel = Mathf.Max(WantedLevel, 1);
                return FriskOutcome.FledChase;
            }

            _friskElapsed += Mathf.Max(0f, deltaTime);
            if (_friskElapsed < FriskDurationSeconds)
            {
                return FriskOutcome.InProgress;
            }

            IsFriskActive = false;
            if (hasContraband)
            {
                State = NpcBrainState.Chase;
                WantedLevel = Mathf.Max(WantedLevel, 1);
                return FriskOutcome.ContrabandArrest;
            }

            State = NpcBrainState.Patrol;
            return FriskOutcome.CleanReleased;
        }

        public void RegisterCrime(CrimeType crimeType, float pursuitDuration = SearchClearSeconds)
        {
            IsFriskActive = false;
            State = NpcBrainState.Chase;
            _searchLostSightElapsed = 0f;

            if (crimeType == CrimeType.PoliceAssault)
            {
                WantedLevel = Mathf.Clamp(WantedLevel + 2, 2, 3);
                ReinforcementsRequested = true;
            }
            else if (crimeType == CrimeType.CivilianAssault || crimeType == CrimeType.VehicularAssault || crimeType == CrimeType.CarTheft)
            {
                WantedLevel = Mathf.Max(WantedLevel, 2);
            }
            else
            {
                WantedLevel = Mathf.Max(WantedLevel, 1);
            }
        }

        public void TickSearch(float deltaTime, bool hasLineOfSight)
        {
            if (State != NpcBrainState.Chase && State != NpcBrainState.InvestigateCrime) return;

            if (hasLineOfSight)
            {
                _searchLostSightElapsed = 0f;
                State = NpcBrainState.Chase;
                return;
            }

            State = NpcBrainState.InvestigateCrime;
            _searchLostSightElapsed += Mathf.Max(0f, deltaTime);
            if (_searchLostSightElapsed >= SearchClearSeconds)
            {
                ClearAlert();
            }
        }

        public void ClearAlert()
        {
            State = NpcBrainState.Patrol;
            WantedLevel = 0;
            IsFriskActive = false;
            ReinforcementsRequested = false;
            _friskElapsed = 0f;
            _searchLostSightElapsed = 0f;
        }
    }
}
