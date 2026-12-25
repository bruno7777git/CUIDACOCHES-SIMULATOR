using System;
using System.Collections.Generic;
using Cuidacoches.Data.Survival;

namespace Cuidacoches.Gameplay.Survival
{
    public sealed class StatusEffectRunner
    {
        private sealed class ActiveEffect
        {
            public StatusEffectSO Definition;
            public float RemainingSeconds;
        }

        private readonly List<ActiveEffect> _active = new List<ActiveEffect>();

        public int ActiveCount => _active.Count;
        public bool HasHangover { get; private set; }
        public bool HasSmellDebuff { get; private set; }
        public float MoveSpeedMultiplier { get; private set; } = 1f;
        public float MeleeDamageMultiplier { get; private set; } = 1f;
        public float ThirstDrainMultiplier { get; private set; } = 1f;
        public float ParkingShakeAmount { get; private set; } = 0f;
        public float ColdResist { get; private set; } = 0f;

        public void Apply(StatusEffectSO effect)
        {
            if (effect == null) return;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Definition == effect || (!string.IsNullOrEmpty(effect.Id) && _active[i].Definition.Id == effect.Id))
                {
                    _active[i].RemainingSeconds = Math.Max(_active[i].RemainingSeconds, effect.DurationSeconds);
                    Recalculate();
                    return;
                }
            }

            _active.Add(new ActiveEffect { Definition = effect, RemainingSeconds = effect.DurationSeconds });
            Recalculate();
        }

        public bool Tick(float deltaTime)
        {
            if (deltaTime <= 0f || _active.Count == 0) return false;
            bool changed = false;
            var toApply = new List<StatusEffectSO>();

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                _active[i].RemainingSeconds -= deltaTime;
                if (_active[i].RemainingSeconds <= 0f)
                {
                    var aftermath = _active[i].Definition.AftermathEffect;
                    _active.RemoveAt(i);
                    changed = true;
                    if (aftermath != null) toApply.Add(aftermath);
                }
            }

            for (int i = 0; i < toApply.Count; i++)
            {
                Apply(toApply[i]);
                changed = true;
            }

            if (changed) Recalculate();
            return changed;
        }

        public void ClearAll()
        {
            _active.Clear();
            HasHangover = false;
            HasSmellDebuff = false;
            Recalculate();
        }

        public void FlushAftermathsOnSleep()
        {
            var toApply = new List<StatusEffectSO>();
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var def = _active[i].Definition;
                if (def.IsPositive && def.AftermathEffect != null)
                {
                    toApply.Add(def.AftermathEffect);
                    _active.RemoveAt(i);
                }
                else if (def.IsSmellDebuff || def.IsHangover)
                {
                    _active.RemoveAt(i);
                }
            }
            for (int i = 0; i < toApply.Count; i++) Apply(toApply[i]);
            Recalculate();
        }

        private void Recalculate()
        {
            float move = 1f;
            float dmg = 1f;
            float thirst = 1f;
            float shake = 0f;
            float coldResist = 0f;
            bool hangover = false;
            bool smell = false;

            for (int i = 0; i < _active.Count; i++)
            {
                var d = _active[i].Definition;
                move *= d.MoveSpeedMult;
                dmg *= d.MeleeDamageMult;
                thirst *= d.ThirstDrainMult;
                shake = Math.Max(shake, d.ParkingShakeAmount);
                coldResist = Math.Min(1f, coldResist + Math.Max(0f, d.ColdResist));
                if (d.IsHangover) hangover = true;
                if (d.IsSmellDebuff) smell = true;
            }

            MoveSpeedMultiplier = move;
            MeleeDamageMultiplier = dmg;
            ThirstDrainMultiplier = thirst;
            ParkingShakeAmount = shake;
            ColdResist = coldResist;
            HasHangover = hangover;
            HasSmellDebuff = smell;
        }
    }
}
