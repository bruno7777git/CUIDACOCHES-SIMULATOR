using System;

namespace Cuidacoches.Gameplay.Parking
{
    public sealed class CarKeyingProgress
    {
        private readonly float _requiredHoldSeconds;
        private float _elapsed;

        public float Progress01 => Math.Max(0f, Math.Min(1f, _elapsed / _requiredHoldSeconds));
        public bool IsComplete { get; private set; }

        public CarKeyingProgress(float requiredHoldSeconds = 2.5f)
        {
            _requiredHoldSeconds = Math.Max(0.2f, requiredHoldSeconds);
        }

        public bool Tick(bool held, float deltaTime)
        {
            if (IsComplete) return false;
            if (!held)
            {
                _elapsed = 0f;
                return false;
            }

            if (deltaTime <= 0f) return false;
            _elapsed += deltaTime;
            if (_elapsed >= _requiredHoldSeconds)
            {
                _elapsed = _requiredHoldSeconds;
                IsComplete = true;
                return true;
            }
            return false;
        }
    }
}
