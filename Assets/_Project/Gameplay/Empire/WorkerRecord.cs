using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Empire
{
    /// <summary>Estado persistible de un empleado callejero: perfil oculto, cuadra y caja.</summary>
    public sealed class WorkerRecord
    {
        public const float DefaultCommissionCut = 0.35f;
        public const int DefaultLoyalty = 70;

        public string WorkerId { get; set; } = string.Empty;
        public WorkerPersonality Personality { get; set; } = WorkerPersonality.Reliable;
        public string AssignedZoneId { get; set; } = string.Empty;
        public float CommissionCut { get; set; } = DefaultCommissionCut;
        public float PlayerShare => 1f - CommissionCut;
        public int DeclaredCash { get; set; }
        public int SkimmedCash { get; set; }
        public int ExpectedCarsToday { get; set; }
        public int ExpectedCashToday { get; set; }
        public int ParkedCarsToday { get; set; }
        public int Loyalty { get; set; } = DefaultLoyalty;
        public WorkerWorkState WorkState { get; set; } = WorkerWorkState.Idle;
        public float SlackingSuppressedUntilHour { get; set; }

        public bool IsAssigned => !string.IsNullOrEmpty(AssignedZoneId);

        /// <summary>
        /// Registra la propina bruta de un auto estacionado: el empleado se queda su comision y,
        /// si es Skimmer, desvia una fraccion extra de la parte del jugador a SkimmedCash.
        /// Devuelve lo que suma a DeclaredCash.
        /// </summary>
        public int RecordIncome(int grossTipAmount, float skimFraction01 = 0f)
        {
            if (grossTipAmount <= 0) return 0;
            int playerCut = Mathf.RoundToInt(grossTipAmount * Mathf.Clamp01(PlayerShare));
            if (Personality == WorkerPersonality.Skimmer && skimFraction01 > 0f)
            {
                int skim = Mathf.RoundToInt(playerCut * Mathf.Clamp(skimFraction01, 0.25f, 0.5f));
                playerCut -= skim;
                SkimmedCash += skim;
            }
            if (playerCut < 0) playerCut = 0;
            DeclaredCash += playerCut;
            ParkedCarsToday++;
            return playerCut;
        }
    }
}
