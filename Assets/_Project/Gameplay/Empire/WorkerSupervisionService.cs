using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.Empire
{
    public enum SkimmingConfrontationOutcome
    {
        Recovered,
        FightStarted,
        FalseAccusation
    }

    public readonly struct SkimmingConfrontationResult
    {
        public readonly SkimmingConfrontationOutcome Outcome;
        public readonly int RecoveredAmount;
        public readonly bool WorkerQuit;

        public bool FightStarted => Outcome == SkimmingConfrontationOutcome.FightStarted;

        public SkimmingConfrontationResult(SkimmingConfrontationOutcome outcome, int recoveredAmount, bool workerQuit)
        {
            Outcome = outcome;
            RecoveredAmount = recoveredAmount;
            WorkerQuit = workerQuit;
        }
    }

    /// <summary>
    /// Acciones de supervision fisica: cobrar caja declarada, apurar al vago y reclamar
    /// plata afanada (con pelea posible o penalizacion por acusacion falsa).
    /// </summary>
    public sealed class WorkerSupervisionService
    {
        public const float SlackingSuppressionHours = 6f;
        public const int ScoldWhileWorkingLoyaltyPenalty = 10;
        public const int FalseAccusationLoyaltyPenalty = 25;
        public const float DefaultFightBackThreshold = 0.6f;
        public const float ToughFightBackThreshold = 0.35f;

        public int CollectDeclaredCash(WorkerRecord worker, WalletSystem wallet)
        {
            if (worker == null) return 0;
            int declared = Mathf.Max(0, worker.DeclaredCash);
            worker.DeclaredCash = 0;
            if (declared > 0)
            {
                if (wallet != null) wallet.AddMoney(declared, TransactionSource.WorkerIncome);
                EventBus.Publish(new WorkerCollectedEvent(worker.WorkerId, declared, 0));
            }
            return declared;
        }

        public bool ScoldWorker(WorkerRecord worker, float currentHour)
        {
            if (worker == null) return false;
            if (worker.WorkState == WorkerWorkState.Slacking)
            {
                worker.WorkState = WorkerWorkState.Working;
                worker.SlackingSuppressedUntilHour = currentHour + SlackingSuppressionHours;
                return true;
            }
            worker.Loyalty = Mathf.Clamp(worker.Loyalty - ScoldWhileWorkingLoyaltyPenalty, 0, 100);
            return true;
        }

        public SkimmingConfrontationResult ConfrontSkimming(
            WorkerRecord worker,
            WalletSystem wallet,
            float fightBackRoll01,
            WorkerRosterState roster = null,
            StreetZone zone = null)
        {
            if (worker == null) return new SkimmingConfrontationResult(SkimmingConfrontationOutcome.FalseAccusation, 0, false);

            if (worker.SkimmedCash <= 0)
            {
                worker.Loyalty = Mathf.Clamp(worker.Loyalty - FalseAccusationLoyaltyPenalty, 0, 100);
                bool quit = worker.Loyalty <= 0;
                if (quit)
                {
                    worker.WorkState = WorkerWorkState.Idle;
                    if (roster != null)
                    {
                        if (zone == null && worker.IsAssigned) zone = FindZoneById(worker.AssignedZoneId);
                        if (zone != null || !worker.IsAssigned) roster.FireWorker(worker.WorkerId, zone);
                    }
                }
                return new SkimmingConfrontationResult(SkimmingConfrontationOutcome.FalseAccusation, 0, quit);
            }

            float threshold = worker.Personality == WorkerPersonality.Tough
                ? ToughFightBackThreshold
                : DefaultFightBackThreshold;
            if (fightBackRoll01 > threshold)
            {
                return new SkimmingConfrontationResult(SkimmingConfrontationOutcome.FightStarted, 0, false);
            }

            int recovered = worker.SkimmedCash;
            worker.SkimmedCash = 0;
            if (wallet != null) wallet.AddMoney(recovered, TransactionSource.WorkerIncome);
            EventBus.Publish(new WorkerCollectedEvent(worker.WorkerId, 0, recovered));
            return new SkimmingConfrontationResult(SkimmingConfrontationOutcome.Recovered, recovered, false);
        }

        private static StreetZone FindZoneById(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return null;
            var zones = UnityEngine.Object.FindObjectsByType<StreetZone>(FindObjectsSortMode.None);
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] != null && zones[i].ZoneId == zoneId) return zones[i];
            }
            return null;
        }

        /// <summary>Recupera la plata afanada tras ganarle la pelea al empleado que se retobo.</summary>
        public int RecoverSkimmedAfterFight(WorkerRecord worker, WalletSystem wallet)
        {
            if (worker == null) return 0;
            int recovered = Mathf.Max(0, worker.SkimmedCash);
            worker.SkimmedCash = 0;
            if (recovered > 0)
            {
                if (wallet != null) wallet.AddMoney(recovered, TransactionSource.WorkerIncome);
                EventBus.Publish(new WorkerCollectedEvent(worker.WorkerId, 0, recovered));
            }
            return recovered;
        }
    }
}
