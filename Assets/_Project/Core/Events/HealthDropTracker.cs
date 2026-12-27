using UnityEngine;

namespace Cuidacoches.Core.Events
{
    /// <summary>
    /// Filters health snapshots and reports when accumulated damage reaches a threshold.
    /// Ignores the first snapshot (baseline), repeated values and healing.
    /// </summary>
    public sealed class HealthDropTracker
    {
        private readonly float _minimumDrop;
        private float _lastHealth;
        private float _pendingDrop;
        private bool _hasBaseline;

        public HealthDropTracker(float minimumDrop)
        {
            _minimumDrop = Mathf.Max(0f, minimumDrop);
        }

        public bool HasBaseline => _hasBaseline;
        public float PendingDrop => _pendingDrop;

        public void Reset()
        {
            _hasBaseline = false;
            _pendingDrop = 0f;
            _lastHealth = 0f;
        }

        public bool Observe(float health)
        {
            if (!_hasBaseline)
            {
                _lastHealth = health;
                _pendingDrop = 0f;
                _hasBaseline = true;
                return false;
            }

            float delta = _lastHealth - health;
            _lastHealth = health;

            if (delta < 0f)
            {
                _pendingDrop = 0f;
                return false;
            }

            if (delta <= 0f) return false;

            _pendingDrop += delta;
            if (_pendingDrop > 0f && _pendingDrop >= _minimumDrop)
            {
                _pendingDrop = 0f;
                return true;
            }

            return false;
        }
    }
}
