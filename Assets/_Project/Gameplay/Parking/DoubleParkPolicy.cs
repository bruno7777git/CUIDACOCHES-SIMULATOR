using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Parking
{
    public static class DoubleParkPolicy
    {
        public const float BaseIllegalTipMultiplier = 1.5f;
        public const float PeakHourTipMultiplier = 1.85f;
        public const float MatchDayPeakTipMultiplier = 2.2f;
        public const float RainRiskMultiplier = 0.80f;
        public const float BaseInspectorChance = 0.30f;
        public const float MatchDayInspectorChanceBonus = 0.15f;
        public const float PoliceRaidInspectorBonus = 0.25f;
        public const float WarningWindowSeconds = 10f;

        public static float GetTipMultiplier(TimeBlock block, bool isMatchDay, bool isNightRush = false)
        {
            if (isMatchDay && (block == TimeBlock.Afternoon || isNightRush))
            {
                return MatchDayPeakTipMultiplier;
            }
            if (block == TimeBlock.Afternoon || isMatchDay)
            {
                return PeakHourTipMultiplier;
            }
            return BaseIllegalTipMultiplier;
        }

        public static int CalculateBonusTip(int baseTipPaid, TimeBlock block, bool isMatchDay, bool isNightRush = false)
        {
            if (baseTipPaid <= 0) return 0;
            float mult = GetTipMultiplier(block, isMatchDay, isNightRush);
            return Mathf.RoundToInt(baseTipPaid * (mult - 1f));
        }

        public static float CalculateInspectorRisk(float ledgerRiskMultiplier, bool isMatchDay, bool isPoliceRaidActive, bool isRaining)
        {
            float raw = BaseInspectorChance
                + (isMatchDay ? MatchDayInspectorChanceBonus : 0f)
                + (isPoliceRaidActive ? PoliceRaidInspectorBonus : 0f);
            raw *= Mathf.Clamp(ledgerRiskMultiplier, 0.1f, 2f);
            if (isRaining)
            {
                raw *= RainRiskMultiplier;
            }
            return Mathf.Clamp(raw, 0.05f, 0.95f);
        }

        public static bool ShouldTriggerInspector(float risk01, float roll01)
        {
            return roll01 < Mathf.Clamp01(risk01);
        }
    }
}
