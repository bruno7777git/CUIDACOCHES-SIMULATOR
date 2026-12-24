using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Crime
{
    public readonly struct MuggingResolution
    {
        public readonly bool Allowed;
        public readonly MuggingOutcome Outcome;
        public readonly int CashTaken;
        public readonly string ItemId;
        public readonly float AlertRadiusMeters;
        public readonly float VisibilityRadius;

        public MuggingResolution(
            bool allowed,
            MuggingOutcome outcome,
            int cashTaken,
            string itemId,
            float alertRadiusMeters,
            float visibilityRadius)
        {
            Allowed = allowed;
            Outcome = outcome;
            CashTaken = cashTaken;
            ItemId = itemId;
            AlertRadiusMeters = alertRadiusMeters;
            VisibilityRadius = visibilityRadius;
        }
    }

    /// <summary>
    /// Logica pura de reaccion del peaton asaltado, ponderada por barrio:
    /// se entrega con plata/objeto, se retoba y pelea, o sale corriendo alertando 22 m.
    /// </summary>
    public static class PedestrianMuggingResolver
    {
        public const float DefaultVisibilityRadius = 14f;
        public const float FledAlertRadiusMeters = 22f;

        public static MuggingResolution Resolve(string neighborhoodId, float reactionRoll01, bool playerHasWeapon)
        {
            if (!playerHasWeapon)
            {
                return new MuggingResolution(false, MuggingOutcome.Surrendered, 0, string.Empty, 0f, 0f);
            }

            bool peligroso = string.Equals(neighborhoodId, "peligroso", System.StringComparison.OrdinalIgnoreCase);
            bool ricos = string.Equals(neighborhoodId, "ricos", System.StringComparison.OrdinalIgnoreCase);
            float surrenderChance = peligroso ? 0.30f : ricos ? 0.60f : 0.55f;
            float fightChance = peligroso ? 0.45f : ricos ? 0.15f : 0.20f;
            float roll = Mathf.Clamp01(reactionRoll01);

            if (roll < surrenderChance)
            {
                int minCash = ricos ? 60 : 20;
                int maxCash = ricos ? 180 : peligroso ? 80 : 100;
                float t = surrenderChance > 0f ? Mathf.Clamp01(roll / surrenderChance) : 0f;
                int cash = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(minCash, maxCash, t)), minCash, maxCash);
                string itemId = roll < surrenderChance * 0.5f
                    ? (ricos ? "item_loot_phone" : "item_loot_wallet")
                    : string.Empty;
                return new MuggingResolution(true, MuggingOutcome.Surrendered, cash, itemId, 0f, DefaultVisibilityRadius);
            }

            if (roll < surrenderChance + fightChance)
            {
                return new MuggingResolution(true, MuggingOutcome.FoughtBack, 0, string.Empty, 0f, DefaultVisibilityRadius);
            }

            return new MuggingResolution(true, MuggingOutcome.Fled, 0, string.Empty, FledAlertRadiusMeters, FledAlertRadiusMeters);
        }
    }
}
