using System;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.World
{
    public sealed class TrafficLightCycle
    {
        private readonly float _redSeconds;
        private readonly float _greenSeconds;
        private readonly float _yellowSeconds;

        public TrafficLightPhase Phase { get; private set; }
        public float RemainingSeconds { get; private set; }

        public float CurrentPhaseDuration => GetDuration(Phase);

        public TrafficLightCycle(float redSeconds = 13f, float greenSeconds = 10f, float yellowSeconds = 3f, TrafficLightPhase startPhase = TrafficLightPhase.Red)
        {
            _redSeconds = Math.Max(1f, redSeconds);
            _greenSeconds = Math.Max(1f, greenSeconds);
            _yellowSeconds = Math.Max(0.5f, yellowSeconds);
            Phase = startPhase;
            RemainingSeconds = GetDuration(Phase);
        }

        public bool Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f) return false;

            bool changed = false;
            RemainingSeconds -= deltaTime;

            while (RemainingSeconds <= 0f)
            {
                float overflow = -RemainingSeconds;
                Phase = NextPhase(Phase);
                RemainingSeconds = GetDuration(Phase) - overflow;
                changed = true;
            }

            return changed;
        }

        private float GetDuration(TrafficLightPhase phase)
        {
            return phase switch
            {
                TrafficLightPhase.Red => _redSeconds,
                TrafficLightPhase.Green => _greenSeconds,
                _ => _yellowSeconds
            };
        }

        private static TrafficLightPhase NextPhase(TrafficLightPhase current)
        {
            return current switch
            {
                TrafficLightPhase.Red => TrafficLightPhase.Green,
                TrafficLightPhase.Green => TrafficLightPhase.Yellow,
                _ => TrafficLightPhase.Red
            };
        }
    }
}
