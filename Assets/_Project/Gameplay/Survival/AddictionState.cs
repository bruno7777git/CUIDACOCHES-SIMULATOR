using System;
using System.Collections.Generic;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Survival
{
    public sealed class AddictionState
    {
        private static readonly AddictionAxis[] AllAxes =
        {
            AddictionAxis.Nicotine,
            AddictionAxis.Alcohol,
            AddictionAxis.Substances
        };

        private readonly Dictionary<AddictionAxis, float> _levels = new Dictionary<AddictionAxis, float>();
        private readonly Dictionary<AddictionAxis, float> _cravings = new Dictionary<AddictionAxis, float>();

        public AddictionState(float initialNicotine = 1.0f, float initialAlcohol = 1.0f, float initialSubstances = 0.0f)
        {
            _levels[AddictionAxis.Nicotine] = Math.Max(0f, initialNicotine);
            _levels[AddictionAxis.Alcohol] = Math.Max(0f, initialAlcohol);
            _levels[AddictionAxis.Substances] = Math.Max(0f, initialSubstances);

            _cravings[AddictionAxis.Nicotine] = initialNicotine > 0f ? 25f : 0f;
            _cravings[AddictionAxis.Alcohol] = initialAlcohol > 0f ? 20f : 0f;
            _cravings[AddictionAxis.Substances] = 0f;
        }

        public float GetLevel(AddictionAxis axis) => _levels.TryGetValue(axis, out var v) ? v : 0f;
        public float GetCraving(AddictionAxis axis) => _cravings.TryGetValue(axis, out var v) ? v : 0f;

        public void SetRaw(AddictionAxis axis, float level, float craving)
        {
            if (axis == AddictionAxis.None) return;
            _levels[axis] = Math.Max(GetLevel(axis), level); // Permanent: never lowers
            _cravings[axis] = Math.Max(0f, Math.Min(100f, craving));
        }

        public float MaxCraving
        {
            get
            {
                float max = 0f;
                foreach (var kv in _cravings)
                {
                    if (kv.Value > max) max = kv.Value;
                }
                return max;
            }
        }

        public bool IsInWithdrawal(float threshold = 70f)
        {
            foreach (var kv in _levels)
            {
                if (kv.Value > 0f && GetCraving(kv.Key) >= threshold) return true;
            }
            return false;
        }

        public void Tick(float deltaTime, float baseCravingFillPerSec, float withdrawalThreshold)
        {
            if (deltaTime <= 0f) return;

            for (int i = 0; i < AllAxes.Length; i++)
            {
                var axis = AllAxes[i];
                float level = GetLevel(axis);
                if (level <= 0f) continue;

                // Higher permanent addiction level grows craving faster
                float grow = baseCravingFillPerSec * (1f + (level - 1f) * 0.35f) * deltaTime;
                _cravings[axis] = Math.Min(100f, GetCraving(axis) + grow);
            }
        }

        public void Consume(AddictionAxis axis, float severityGain, float cravingRelief)
        {
            if (axis == AddictionAxis.None) return;

            // Addiction is permanent & escalates with every use
            _levels[axis] = GetLevel(axis) + Math.Max(0f, severityGain);
            _cravings[axis] = Math.Max(0f, GetCraving(axis) - Math.Max(0f, cravingRelief));
        }
    }
}
