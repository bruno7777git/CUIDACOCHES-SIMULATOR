using UnityEngine;
using Cuidacoches.Data.Progression;

namespace Cuidacoches.Gameplay.Progression
{
    public sealed class ProgressionState
    {
        private readonly ProgressionConfigSO _config;

        public int Level { get; private set; } = 1;
        public int Xp { get; private set; } = 0;
        public int SkillPoints { get; private set; } = 0;
        public int MaxLevel => _config != null ? Mathf.Max(1, _config.MaxLevel) : 20;
        public int XpToNextLevel => Level >= MaxLevel ? 0 : GetXpNeededForLevel(Level);

        public ProgressionState(ProgressionConfigSO config)
        {
            _config = config;
        }

        public int GetXpNeededForLevel(int level)
        {
            float baseXp = _config != null ? _config.BaseXp : 100f;
            float exponent = _config != null ? _config.Exponent : 1.45f;
            int safeLevel = Mathf.Max(1, level);
            return Mathf.RoundToInt(baseXp * Mathf.Pow(safeLevel, exponent));
        }

        /// <summary>Grants XP and returns how many levels were gained.</summary>
        public int GainXp(int amount)
        {
            if (Level >= MaxLevel)
            {
                Xp = 0;
                return 0;
            }
            if (amount <= 0) return 0;

            Xp += amount;
            int levelsGained = 0;
            int guard = 0;
            while (Level < MaxLevel && Xp >= GetXpNeededForLevel(Level) && guard < 1000)
            {
                Xp -= GetXpNeededForLevel(Level);
                Level++;
                SkillPoints++;
                levelsGained++;
                guard++;
            }
            if (Level >= MaxLevel) Xp = 0;
            return levelsGained;
        }

        public bool TrySpendSkillPoints(int amount)
        {
            if (amount <= 0) return true;
            if (SkillPoints < amount) return false;
            SkillPoints -= amount;
            return true;
        }

        public void SetRaw(int level, int xp, int skillPoints)
        {
            Level = Mathf.Clamp(level, 1, MaxLevel);
            Xp = Level >= MaxLevel ? 0 : Mathf.Max(0, xp);
            SkillPoints = Mathf.Max(0, skillPoints);
        }

        public void Reset()
        {
            Level = 1;
            Xp = 0;
            SkillPoints = 0;
        }
    }
}
