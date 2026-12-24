using System;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Prison
{
    public readonly struct PrisonExitOutcome
    {
        public readonly bool Success;
        public readonly PrisonExitMethod Method;
        public readonly int PaidAmount;
        public readonly int HoursLost;
        public readonly int WantedStarsOnExit;
        public readonly int ReputationPenalty;

        public PrisonExitOutcome(
            bool success,
            PrisonExitMethod method,
            int paidAmount,
            int hoursLost,
            int wantedStarsOnExit,
            int reputationPenalty = 0)
        {
            Success = success;
            Method = method;
            PaidAmount = paidAmount;
            HoursLost = hoursLost;
            WantedStarsOnExit = wantedStarsOnExit;
            ReputationPenalty = reputationPenalty;
        }
    }

    /// <summary>
    /// Aplica las consecuencias exactas de las 4 salidas de la carcel sobre billetera,
    /// estrellas de Marcado, reloj y reputacion callejera.
    /// </summary>
    public static class PrisonExitResolver
    {
        public const int SnitchReputationPenalty = -15;

        public static PrisonExitOutcome TryExitByBail(
            PrisonSessionState session,
            WalletSystem wallet,
            PlayerRecognitionState recognition)
        {
            if (session == null) return new PrisonExitOutcome(false, PrisonExitMethod.Bail, 0, 0, recognition != null ? recognition.WantedStars : 0);
            int bail = session.BailCost;
            if (wallet == null || !wallet.TrySpend(bail, TransactionSource.PrisonBail))
            {
                return new PrisonExitOutcome(false, PrisonExitMethod.Bail, 0, 0, recognition != null ? recognition.WantedStars : 0);
            }

            recognition?.ClearOnLegalRelease();
            EventBus.Publish(new PrisonExitedEvent(PrisonExitMethod.Bail, bail, 2, 0));
            return new PrisonExitOutcome(true, PrisonExitMethod.Bail, bail, 2, 0);
        }

        public static PrisonExitOutcome ExitByServeSentence(
            PrisonSessionState session,
            PlayerRecognitionState recognition)
        {
            if (session == null) return new PrisonExitOutcome(false, PrisonExitMethod.ServeSentence, 0, 0, recognition != null ? recognition.WantedStars : 0);
            recognition?.ClearOnLegalRelease();
            EventBus.Publish(new PrisonExitedEvent(PrisonExitMethod.ServeSentence, 0, 4, 0));
            return new PrisonExitOutcome(true, PrisonExitMethod.ServeSentence, 0, 4, 0);
        }

        public static PrisonExitOutcome TryExitByEscape(
            PrisonSessionState session,
            bool minigameSucceeded,
            PlayerRecognitionState recognition)
        {
            int currentStars = recognition != null ? recognition.WantedStars : 0;
            if (session == null || !session.HasEscapeTool || !minigameSucceeded)
            {
                return new PrisonExitOutcome(false, PrisonExitMethod.Escape, 0, 0, currentStars);
            }

            int stars = Mathf.Clamp(1 + session.EscapeFailures, 1, 2);
            if (recognition != null)
            {
                recognition.RestoreWantedStars(stars);
                EventBus.Publish(new PlayerMarkedStateChangedEvent(stars, false));
            }
            EventBus.Publish(new PrisonExitedEvent(PrisonExitMethod.Escape, 0, 0, stars));
            return new PrisonExitOutcome(true, PrisonExitMethod.Escape, 0, 0, stars);
        }

        public static PrisonExitOutcome ExitBySnitch(
            PrisonSessionState session,
            PlayerRecognitionState recognition,
            Action<int> applyReputationPenalty)
        {
            if (session == null) return new PrisonExitOutcome(false, PrisonExitMethod.Snitch, 0, 0, recognition != null ? recognition.WantedStars : 0);
            recognition?.ClearOnLegalRelease();
            applyReputationPenalty?.Invoke(SnitchReputationPenalty);
            EventBus.Publish(new PrisonExitedEvent(PrisonExitMethod.Snitch, 0, 0, 0));
            return new PrisonExitOutcome(true, PrisonExitMethod.Snitch, 0, 0, 0, SnitchReputationPenalty);
        }
    }
}
