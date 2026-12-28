using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Audio
{
    public struct AudioCueDefinition
    {
        public SfxCueId CueId;
        public float FrequencyHz;
        public float DurationSeconds;
        public float Volume;
        public bool Noise;

        public AudioCueDefinition(SfxCueId cueId, float frequencyHz, float durationSeconds, float volume, bool noise = false)
        {
            CueId = cueId;
            FrequencyHz = frequencyHz;
            DurationSeconds = durationSeconds;
            Volume = volume;
            Noise = noise;
        }
    }

    public static class AudioCueRouter
    {
        public static SfxCueId Resolve(object evt)
        {
            if (evt == null) return SfxCueId.None;
            if (evt is ParkingCompletedEvent parking)
            {
                if (parking.Grade == ParkingGrade.Crashed) return SfxCueId.CarCrash;
                return parking.TipAmount > 0 ? SfxCueId.Coin : SfxCueId.None;
            }
            if (evt is ParkingTipCollectedEvent tip)
            {
                if (tip.TipAmount >= 50) return SfxCueId.CashRegister;
                return tip.TipAmount > 0 ? SfxCueId.Coin : SfxCueId.None;
            }
            if (evt is ValetCompletedEvent valet)
            {
                if (valet.Grade == ParkingGrade.Crashed) return SfxCueId.CarCrash;
                return valet.CaughtStealing ? SfxCueId.Thump : SfxCueId.Coin;
            }
            if (evt is WindshieldCleanedEvent) return SfxCueId.ClothWipe;
            if (evt is CarScratchedEvent) return SfxCueId.Scrape;
            if (evt is ExcretionPerformedEvent excretion) return excretion.IsPoop ? SfxCueId.Poop : SfxCueId.Pee;
            if (evt is NpcDamagedEvent) return SfxCueId.Punch;
            if (evt is PlayerKnockedOutEvent) return SfxCueId.Thump;
            if (evt is PlayerArrestedEvent) return SfxCueId.Thump;
            if (evt is PhoneMessageReceivedEvent) return SfxCueId.PhoneBuzz;
            if (evt is LevelUpEvent) return SfxCueId.LevelUp;
            if (evt is SkillUnlockedEvent) return SfxCueId.LevelUp;
            if (evt is MilestoneCompletedEvent) return SfxCueId.LevelUp;
            if (evt is MoneyChangedEvent money)
            {
                if (money.Delta >= 50) return SfxCueId.CashRegister;
                if (money.Delta > 0) return SfxCueId.Coin;
                return SfxCueId.None;
            }
            if (evt is ItemSoldEvent) return SfxCueId.CashRegister;
            if (evt is DriverBarkEvent bark && !string.IsNullOrEmpty(bark.EntryKey))
            {
                if (bark.EntryKey.Contains("horn") || bark.EntryKey.Contains("impatient") || bark.EntryKey.Contains("rush"))
                    return SfxCueId.CarHorn;
            }
            return SfxCueId.None;
        }

        /// <summary>
        /// Cues que pertenecen al mundo y deben sonar en 3D desde una posición.
        /// El resto (dinero, nivel, celular, sirena) es feedback global en 2D.
        /// </summary>
        public static bool IsWorldCue(SfxCueId cueId)
        {
            switch (cueId)
            {
                case SfxCueId.Punch:
                case SfxCueId.Thump:
                case SfxCueId.BrakeScreech:
                case SfxCueId.CarCrash:
                case SfxCueId.Scrape:
                case SfxCueId.LighterFlick:
                case SfxCueId.BottleOpen:
                case SfxCueId.Pee:
                case SfxCueId.Poop:
                case SfxCueId.ClothWipe:
                case SfxCueId.CarHorn:
                    return true;
                default:
                    return false;
            }
        }

        public static AudioCueDefinition GetDefinition(SfxCueId cueId)
        {
            switch (cueId)
            {
                case SfxCueId.Punch: return new AudioCueDefinition(cueId, 180f, 0.09f, 0.65f);
                case SfxCueId.Thump: return new AudioCueDefinition(cueId, 80f, 0.18f, 0.75f);
                case SfxCueId.BrakeScreech: return new AudioCueDefinition(cueId, 900f, 0.35f, 0.5f);
                case SfxCueId.CarCrash: return new AudioCueDefinition(cueId, 65f, 0.4f, 0.8f, noise: true);
                case SfxCueId.Scrape: return new AudioCueDefinition(cueId, 1400f, 0.3f, 0.55f, noise: true);
                case SfxCueId.Coin: return new AudioCueDefinition(cueId, 1200f, 0.12f, 0.55f);
                case SfxCueId.LighterFlick: return new AudioCueDefinition(cueId, 2000f, 0.08f, 0.45f);
                case SfxCueId.BottleOpen: return new AudioCueDefinition(cueId, 700f, 0.1f, 0.55f);
                case SfxCueId.Pee: return new AudioCueDefinition(cueId, 500f, 0.3f, 0.35f, noise: true);
                case SfxCueId.Poop: return new AudioCueDefinition(cueId, 120f, 0.25f, 0.45f);
                case SfxCueId.PhoneBuzz: return new AudioCueDefinition(cueId, 440f, 0.2f, 0.5f);
                case SfxCueId.LevelUp: return new AudioCueDefinition(cueId, 880f, 0.25f, 0.55f);
                case SfxCueId.ClothWipe: return new AudioCueDefinition(cueId, 300f, 0.15f, 0.35f, noise: true);
                case SfxCueId.CarHorn: return new AudioCueDefinition(cueId, 420f, 0.34f, 0.50f);
                case SfxCueId.PoliceSiren: return new AudioCueDefinition(cueId, 820f, 1.4f, 0.35f);
                case SfxCueId.CashRegister: return new AudioCueDefinition(cueId, 1320f, 0.24f, 0.55f);
                default: return new AudioCueDefinition(SfxCueId.None, 0f, 0f, 0f);
            }
        }
    }
}
