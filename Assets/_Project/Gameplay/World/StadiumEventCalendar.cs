using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;

namespace Cuidacoches.Gameplay.World
{
    /// <summary>Weekly stadium calendar (match/concert days) and neighborhood traffic/tip rules.</summary>
    public static class StadiumEventCalendar
    {
        public const float EstadioMatchDayTrafficMultiplier = 2.6f;
        public const float EstadioMatchDayTipMultiplier = 1.5f;
        public const float NightClubTrafficBonus = 1.4f;

        public static bool IsStadiumMatchDay(int dayNumber)
        {
            if (dayNumber <= 0) return false;
            int mod = dayNumber % 7;
            return mod == 2 || mod == 5 || mod == 0;
        }

        public static bool IsStadium(NeighborhoodConfigSO barrio)
        {
            return barrio != null && (barrio.HasStadium || barrio.NeighborhoodId == "estadio");
        }

        public static float GetEffectiveTrafficMultiplier(NeighborhoodConfigSO barrio, int dayNumber, TimeBlock block)
        {
            if (barrio == null) return 1f;
            if (IsStadium(barrio) && IsStadiumMatchDay(dayNumber))
            {
                return barrio.StadiumMatchDayTrafficMultiplier > 0f
                    ? barrio.StadiumMatchDayTrafficMultiplier
                    : EstadioMatchDayTrafficMultiplier;
            }
            float mult = barrio.TrafficMultiplier;
            if (barrio.HasAlwaysOpenClubs && block == TimeBlock.Night)
            {
                mult *= NightClubTrafficBonus;
            }
            return mult;
        }

        public static float GetEffectiveTipMultiplier(NeighborhoodConfigSO barrio, int dayNumber)
        {
            if (barrio == null) return 1f;
            float mult = barrio.TipMultiplier;
            if (IsStadium(barrio) && IsStadiumMatchDay(dayNumber))
            {
                mult *= barrio.StadiumMatchDayTipMultiplier > 0f
                    ? barrio.StadiumMatchDayTipMultiplier
                    : EstadioMatchDayTipMultiplier;
            }
            return mult;
        }
    }
}
