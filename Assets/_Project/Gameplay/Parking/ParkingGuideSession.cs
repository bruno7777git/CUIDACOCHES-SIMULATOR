using System;

namespace Cuidacoches.Gameplay.Parking
{
    public enum ParkingGuideState
    {
        WaitingBeckon,
        Reversing,
        PausedByDriver,
        BrakingCommitted,
        Completed,
        Aborted
    }

    public sealed class ParkingGuideSession
    {
        private readonly float _obstacleLimitMeters;
        private readonly float _reverseSpeed;
        private readonly float _effectiveBrakeDelay;
        private readonly float _deceleration;
        private readonly bool _spontaneousPauseEnabled;
        private readonly float _pauseIntervalSeconds;
        private readonly bool _hasPhysicalObstacleBehind;
        private readonly float _speedSurgeVariance;

        private float _pauseTimer;
        private float _brakeDelayRemaining;
        private float _reversingElapsed;
        private bool _waitingFreshBeckonAfterPause;

        public ParkingGuideState State { get; private set; } = ParkingGuideState.WaitingBeckon;
        public float CurrentPositionMeters { get; private set; }
        public float CurrentSpeedMps { get; private set; }
        public bool Collided { get; private set; }

        public ParkingGuideSession(
            float startPosMeters,
            float obstacleLimitMeters,
            float reverseSpeed,
            float brakeDelaySeconds,
            bool spontaneousPauseEnabled,
            float pauseIntervalSeconds,
            float weatherBrakeMult = 1f,
            bool isNightWithoutFlashlight = false,
            bool hasPhysicalObstacleBehind = true,
            float speedSurgeVariance = 0f)
        {
            CurrentPositionMeters = startPosMeters;
            _obstacleLimitMeters = obstacleLimitMeters;
            _reverseSpeed = Math.Max(0.2f, reverseSpeed);
            float safeWeatherMult = Math.Max(1f, weatherBrakeMult);
            float nightExtraDelay = isNightWithoutFlashlight ? 0.15f : 0f;
            _effectiveBrakeDelay = Math.Max(0f, brakeDelaySeconds + nightExtraDelay);
            _deceleration = _reverseSpeed / (0.20f * safeWeatherMult);
            _spontaneousPauseEnabled = spontaneousPauseEnabled;
            _pauseIntervalSeconds = Math.Max(0.5f, pauseIntervalSeconds);
            _hasPhysicalObstacleBehind = hasPhysicalObstacleBehind;
            _speedSurgeVariance = Math.Max(0f, speedSurgeVariance);
        }

        public void SetBeckonHeld(bool held)
        {
            if (State == ParkingGuideState.BrakingCommitted ||
                State == ParkingGuideState.Completed ||
                State == ParkingGuideState.Aborted)
            {
                return;
            }

            if (held)
            {
                if (State == ParkingGuideState.WaitingBeckon ||
                    (State == ParkingGuideState.PausedByDriver && !_waitingFreshBeckonAfterPause))
                {
                    State = ParkingGuideState.Reversing;
                    CurrentSpeedMps = _reverseSpeed;
                    _pauseTimer = 0f;
                }
            }
            else
            {
                if (State == ParkingGuideState.PausedByDriver)
                {
                    _waitingFreshBeckonAfterPause = false;
                }
                else if (State == ParkingGuideState.Reversing)
                {
                    TriggerStopSignal();
                }
            }
        }

        public void TriggerStopSignal()
        {
            if (State == ParkingGuideState.Reversing)
            {
                State = ParkingGuideState.BrakingCommitted;
                _brakeDelayRemaining = _effectiveBrakeDelay;
                return;
            }

            if (State == ParkingGuideState.PausedByDriver)
            {
                CurrentSpeedMps = 0f;
                State = ParkingGuideState.Completed;
            }
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            if (State == ParkingGuideState.Completed || State == ParkingGuideState.Aborted) return;

            if (State == ParkingGuideState.Reversing)
            {
                _reversingElapsed += deltaTime;
                float surgeMult = _speedSurgeVariance > 0f
                    ? 1f + (float)Math.Sin(_reversingElapsed * 6.5f) * (_speedSurgeVariance * 0.5f)
                    : 1f;
                CurrentSpeedMps = Math.Max(0.2f, _reverseSpeed * surgeMult);
                AdvanceAndCheckCollision(CurrentSpeedMps * deltaTime);
                if (State == ParkingGuideState.Completed) return;

                if (_spontaneousPauseEnabled)
                {
                    _pauseTimer += deltaTime;
                    if (_pauseTimer >= _pauseIntervalSeconds)
                    {
                        CurrentSpeedMps = 0f;
                        State = ParkingGuideState.PausedByDriver;
                        _waitingFreshBeckonAfterPause = true;
                    }
                }
            }
            else if (State == ParkingGuideState.BrakingCommitted)
            {
                float dt = deltaTime;
                if (_brakeDelayRemaining > 0f)
                {
                    float delaySlice = Math.Min(_brakeDelayRemaining, dt);
                    _brakeDelayRemaining -= delaySlice;
                    dt -= delaySlice;
                    AdvanceAndCheckCollision(CurrentSpeedMps * delaySlice);
                    if (State == ParkingGuideState.Completed) return;
                }

                if (dt > 0f)
                {
                    float nextSpeed = Math.Max(0f, CurrentSpeedMps - _deceleration * dt);
                    float avgSpeed = (CurrentSpeedMps + nextSpeed) * 0.5f;
                    CurrentSpeedMps = nextSpeed;
                    AdvanceAndCheckCollision(avgSpeed * dt);
                    if (State == ParkingGuideState.Completed) return;

                    if (CurrentSpeedMps <= 0.001f)
                    {
                        CurrentSpeedMps = 0f;
                        State = ParkingGuideState.Completed;
                    }
                }
            }
        }

        public void Abort()
        {
            CurrentSpeedMps = 0f;
            State = ParkingGuideState.Aborted;
        }

        private void AdvanceAndCheckCollision(float distance)
        {
            CurrentPositionMeters -= distance;
            if (_hasPhysicalObstacleBehind)
            {
                if (CurrentPositionMeters <= _obstacleLimitMeters)
                {
                    CurrentPositionMeters = _obstacleLimitMeters;
                    CurrentSpeedMps = 0f;
                    Collided = true;
                    State = ParkingGuideState.Completed;
                }
            }
            else if (CurrentPositionMeters <= 0f)
            {
                CurrentPositionMeters = 0f;
                CurrentSpeedMps = 0f;
                State = ParkingGuideState.Completed;
            }
        }
    }
}
