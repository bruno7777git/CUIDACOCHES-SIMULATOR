using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.Combat
{
    public class PlayerKoHandler : MonoBehaviour
    {
        [SerializeField] private SurvivalRuntime survivalRuntime;
        [SerializeField] private Transform policeStationSpawn;

        private WalletSystem _wallet;
        private IJailFlowHandler _jailHandler;
        private float _lastPoliceReleaseTime = -9999f;

        public bool JustReleasedFromJail => (Time.time - _lastPoliceReleaseTime) < 60f;
        public bool IsInvulnerable { get; private set; }

        public void SetInvulnerable(bool invulnerable)
        {
            IsInvulnerable = invulnerable;
        }

        public void Configure(SurvivalRuntime survival, WalletSystem wallet, IJailFlowHandler jailHandler = null, Transform stationSpawn = null)
        {
            survivalRuntime = survival;
            _wallet = wallet;
            _jailHandler = jailHandler ?? new QuickFineJailHandler(wallet, survival != null ? survival.Inventory : null);
            if (stationSpawn != null) policeStationSpawn = stationSpawn;
        }

        public void SetJailHandler(IJailFlowHandler handler)
        {
            _jailHandler = handler;
        }

        public KoOutcome ApplyIncomingDamage(float damage, bool fromPolice, string attackerId, bool isBlocking = false)
        {
            if (IsInvulnerable)
            {
                return default;
            }
            if (survivalRuntime == null || survivalRuntime.Survival == null)
            {
                return default;
            }

            float finalDmg = isBlocking ? damage * MeleeCombatLogic.BlockDamageMultiplier : damage;
            survivalRuntime.Survival.Health = Mathf.Max(0f, survivalRuntime.Survival.Health - finalDmg);
            survivalRuntime.PublishVitals();

            if (survivalRuntime.Survival.Health > 0f) return default;

            if (_jailHandler == null)
            {
                _jailHandler = new QuickFineJailHandler(_wallet, survivalRuntime.Inventory);
            }

            var ctx = new ArrestContext(
                attackerId ?? "Police",
                fromPolice ? ArrestReason.PoliceCombatKo : ArrestReason.WitnessedCrime,
                fromPolice ? CrimeType.PoliceAssault : CrimeType.Assault,
                fromPolice ? 60 : 30,
                confiscateContraband: true,
                wasPoliceAssault: fromPolice);

            KoOutcome outcome = PlayerKoResolver.ResolveKo(
                causedByPolice: fromPolice,
                attackerId: attackerId,
                wallet: _wallet,
                inventory: survivalRuntime.Inventory,
                stealPercent01: Random.Range(0.40f, 0.60f),
                jailHandler: _jailHandler,
                policeContext: ctx);

            survivalRuntime.Survival.Health = 100f * outcome.WakeHealthRatio;
            if (outcome.HandledByPolice)
            {
                _lastPoliceReleaseTime = Time.time;
                survivalRuntime.Survival.Hunger = Mathf.Max(0f, survivalRuntime.Survival.Hunger - 20f);
                survivalRuntime.Survival.Thirst = Mathf.Max(0f, survivalRuntime.Survival.Thirst - 25f);
                bool handledByPrison = _jailHandler is Cuidacoches.Gameplay.Prison.PrisonSceneJailHandler prison &&
                                       prison.IsPlayerInPrison;
                if (policeStationSpawn != null && !handledByPrison)
                {
                    transform.position = policeStationSpawn.position;
                }
            }
            survivalRuntime.PublishVitals();
            return outcome;
        }
    }
}
