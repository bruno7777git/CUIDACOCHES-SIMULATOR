using System;
using UnityEngine;

namespace Cuidacoches.Gameplay.Parking
{
    /// <summary>
    /// Simulates a 2D exit trajectory from a parked curb pose into the active traffic lane.
    /// Supports an optional straight reverse pull-out segment when parked closely behind another vehicle.
    /// Advances only while the player beckons ("dale, dale") and checks collision before each move.
    /// </summary>
    public sealed class CarExitSession
    {
        private readonly Vector3 _startPos;
        private readonly Vector3 _reverseEndPos;
        private readonly float _reverseLengthMeters;
        private readonly Vector3 _p0;
        private readonly Vector3 _p1;
        private readonly Vector3 _p2;
        private readonly Vector3 _p3;
        private readonly Quaternion _startRot;
        private readonly Quaternion _targetRot;
        private readonly float _curveLengthMeters;
        private readonly float _totalLengthMeters;
        private readonly float _exitSpeedMetersPerSec;
        private readonly float _brakeDelaySeconds;

        private float _distanceTraveled;
        private float _currentSpeed;
        private float _brakeTimer;
        private bool _wasBeckoning;

        public float Progress01 => _totalLengthMeters > 0.001f ? Mathf.Clamp01(_distanceTraveled / _totalLengthMeters) : 1f;
        public Vector3 CurrentPosition { get; private set; }
        public Quaternion CurrentRotation { get; private set; }
        public bool IsCompleted { get; private set; }
        public bool Collided { get; private set; }
        public bool IsMoving { get; private set; }
        public bool HasReversePullOut => _reverseLengthMeters > 0.01f;
        public float CurveLengthMeters => _totalLengthMeters;

        public CarExitSession(
            Vector3 startPos,
            Quaternion startRot,
            Vector3 targetLanePos,
            Quaternion targetLaneRot,
            float exitSpeedMetersPerSec = 2.8f,
            float brakeDelaySeconds = 0.15f,
            float reversePullOutMeters = 0f)
        {
            _startPos = startPos;
            _p3 = targetLanePos;
            _startRot = startRot;
            _targetRot = targetLaneRot;
            _exitSpeedMetersPerSec = Mathf.Max(0.5f, exitSpeedMetersPerSec);
            _brakeDelaySeconds = Mathf.Max(0f, brakeDelaySeconds);

            Vector3 startFwd = startRot * Vector3.forward;
            Vector3 endFwd = targetLaneRot * Vector3.forward;
            startFwd.y = 0f;
            endFwd.y = 0f;
            if (startFwd.sqrMagnitude < 0.0001f) startFwd = Vector3.forward;
            if (endFwd.sqrMagnitude < 0.0001f) endFwd = Vector3.forward;
            startFwd.Normalize();
            endFwd.Normalize();

            _reverseLengthMeters = Mathf.Max(0f, reversePullOutMeters);
            _reverseEndPos = _startPos - startFwd * _reverseLengthMeters;
            _p0 = _reverseEndPos;

            float straightDist = Vector3.Distance(_p0, targetLanePos);
            float handleLen = Mathf.Max(1.0f, straightDist * (_reverseLengthMeters > 0.01f ? 0.34f : 0.42f));

            _p1 = _p0 + startFwd * handleLen;
            _p2 = _p3 - endFwd * handleLen;

            _curveLengthMeters = EstimateLength(16);
            _totalLengthMeters = _reverseLengthMeters + _curveLengthMeters;
            CurrentPosition = startPos;
            CurrentRotation = startRot;
        }

        public void Tick(
            float deltaTime,
            bool beckoning,
            Func<Vector3, Quaternion, Vector3, Quaternion, bool> isMoveBlocked)
        {
            if (IsCompleted || Collided || deltaTime <= 0f)
            {
                IsMoving = false;
                return;
            }

            if (beckoning)
            {
                _brakeTimer = 0f;
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, _exitSpeedMetersPerSec, (_exitSpeedMetersPerSec / 0.25f) * deltaTime);
            }
            else
            {
                if (_wasBeckoning && _currentSpeed > 0.01f)
                {
                    _brakeTimer = _brakeDelaySeconds;
                }

                if (_brakeTimer > 0f)
                {
                    _brakeTimer = Mathf.Max(0f, _brakeTimer - deltaTime);
                }
                else
                {
                    _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, (_exitSpeedMetersPerSec / 0.15f) * deltaTime);
                }
            }

            _wasBeckoning = beckoning;

            if (_currentSpeed <= 0.001f)
            {
                IsMoving = false;
                return;
            }

            float nextDist = Mathf.Min(_totalLengthMeters, _distanceTraveled + _currentSpeed * deltaTime);
            Vector3 nextPos;
            Quaternion nextRot;

            if (nextDist <= _reverseLengthMeters && _reverseLengthMeters > 0.001f)
            {
                float revT = nextDist / _reverseLengthMeters;
                nextPos = Vector3.Lerp(_startPos, _reverseEndPos, revT);
                nextRot = _startRot;
            }
            else
            {
                float curveDist = nextDist - _reverseLengthMeters;
                float nextT = _curveLengthMeters > 0.001f ? curveDist / _curveLengthMeters : 1f;
                nextPos = EvaluateBezier(nextT);
                Vector3 tangent = EvaluateTangent(nextT);
                nextRot = tangent.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(new Vector3(tangent.x, 0f, tangent.z).normalized, Vector3.up)
                    : Quaternion.Slerp(_startRot, _targetRot, nextT);
            }

            if (isMoveBlocked != null && isMoveBlocked(CurrentPosition, CurrentRotation, nextPos, nextRot))
            {
                Collided = true;
                _currentSpeed = 0f;
                IsMoving = false;
                return;
            }

            _distanceTraveled = nextDist;
            CurrentPosition = nextPos;
            CurrentRotation = nextRot;
            IsMoving = true;

            if (_distanceTraveled >= _totalLengthMeters - 0.001f)
            {
                CurrentPosition = _p3;
                CurrentRotation = _targetRot;
                _currentSpeed = 0f;
                IsMoving = false;
                IsCompleted = true;
            }
        }

        private float EstimateLength(int segments)
        {
            float sum = 0f;
            Vector3 prev = _p0;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 pt = EvaluateBezier(t);
                sum += Vector3.Distance(prev, pt);
                prev = pt;
            }
            return Mathf.Max(0.5f, sum);
        }

        private Vector3 EvaluateBezier(float t)
        {
            float u = 1f - t;
            float tt = t * t;
            float uu = u * u;
            return (uu * u) * _p0
                 + (3f * uu * t) * _p1
                 + (3f * u * tt) * _p2
                 + (tt * t) * _p3;
        }

        private Vector3 EvaluateTangent(float t)
        {
            float u = 1f - t;
            return 3f * u * u * (_p1 - _p0)
                 + 6f * u * t * (_p2 - _p1)
                 + 3f * t * t * (_p3 - _p2);
        }
    }
}
