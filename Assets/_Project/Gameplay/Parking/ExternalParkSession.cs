using System;
using UnityEngine;
using Cuidacoches.Data.Parking;

namespace Cuidacoches.Gameplay.Parking
{
    public readonly struct ExternalParkAlignmentResult
    {
        public readonly float AlignmentScore01;
        public readonly float LateralErrorMeters;
        public readonly float LongitudinalErrorMeters;
        public readonly float SignedLongitudinalErrorMeters;
        public readonly float AngleErrorDeg;
        public readonly bool IsAligned;

        public ExternalParkAlignmentResult(
            float alignmentScore01,
            float lateralErrorMeters,
            float angleErrorDeg,
            bool isAligned,
            float longitudinalErrorMeters = 0f,
            float signedLongitudinalErrorMeters = 0f)
        {
            AlignmentScore01 = alignmentScore01;
            LateralErrorMeters = lateralErrorMeters;
            LongitudinalErrorMeters = longitudinalErrorMeters;
            SignedLongitudinalErrorMeters = signedLongitudinalErrorMeters;
            AngleErrorDeg = angleErrorDeg;
            IsAligned = isAligned;
        }
    }

    /// <summary>
    /// Pure kinematic and evaluation session for remote-driving a vehicle into a curb spot
    /// while the player remains standing on the sidewalk in first-person perspective.
    /// </summary>
    public sealed class ExternalParkSession
    {
        public const float DefaultLateralToleranceMeters = 0.55f;
        public const float DefaultAngleToleranceDegrees = 12f;
        public const float DefaultLongitudinalToleranceMeters = 1.50f;
        public const float SevereImpactSpeedThreshold = 0.8f;
        public const float CollisionCooldownSeconds = 0.4f;

        private float _collisionCooldownRemaining;

        public Vector3 OriginPosition { get; }
        public Vector3 Position { get; private set; }
        public float YawDegrees { get; private set; }
        public float Speed { get; private set; }
        public float SteerAngle { get; private set; }
        public float DamageRatio { get; private set; }
        public int CollisionCount { get; private set; }
        public bool HasCollided => CollisionCount > 0;
        public bool IsMaxDamaged => DamageRatio >= 1f;
        public float MaxRadiusFromOrigin { get; }
        public bool IsOutOfBounds => Vector3.Distance(OriginPosition, Position) > MaxRadiusFromOrigin;

        public float MaxForwardSpeed { get; set; } = 8.5f;
        public float MaxReverseSpeed { get; set; } = 4.5f;
        public float Acceleration { get; set; } = 10.0f;
        public float CoastDeceleration { get; set; } = 6.5f;
        public float HandbrakeDeceleration { get; set; } = 20.0f;
        public float MaxSteerAngleDegrees { get; set; } = 36f;
        public float SteerResponseSpeed { get; set; } = 180f;
        public float WheelbaseMeters { get; set; } = 2.6f;

        public ExternalParkSession(
            Vector3 startPosition,
            float startYawDegrees,
            float maxRadiusFromOrigin = 35f,
            float wheelbaseMeters = 2.6f)
        {
            OriginPosition = startPosition;
            Position = startPosition;
            YawDegrees = Mathf.Repeat(startYawDegrees, 360f);
            MaxRadiusFromOrigin = Math.Max(4f, maxRadiusFromOrigin);
            WheelbaseMeters = Math.Max(0.8f, wheelbaseMeters);
        }

        public void Step(float throttle, float steer, bool handbrake, float dt)
        {
            if (dt <= 0f) return;

            if (_collisionCooldownRemaining > 0f)
            {
                _collisionCooldownRemaining = Mathf.Max(0f, _collisionCooldownRemaining - dt);
            }

            float clampedThrottle = Mathf.Clamp(throttle, -1f, 1f);
            float clampedSteer = Mathf.Clamp(steer, -1f, 1f);

            float targetSteer = clampedSteer * MaxSteerAngleDegrees;
            SteerAngle = Mathf.MoveTowards(SteerAngle, targetSteer, SteerResponseSpeed * dt);

            if (handbrake)
            {
                Speed = Mathf.MoveTowards(Speed, 0f, HandbrakeDeceleration * dt);
            }
            else if (Mathf.Abs(clampedThrottle) > 0.01f)
            {
                float targetSpeed = clampedThrottle > 0f
                    ? clampedThrottle * MaxForwardSpeed
                    : clampedThrottle * MaxReverseSpeed;
                bool brakingAgainstMotion = (Speed > 0.05f && targetSpeed < 0f) || (Speed < -0.05f && targetSpeed > 0f);
                float rate = brakingAgainstMotion ? HandbrakeDeceleration * 0.85f : Acceleration;
                Speed = Mathf.MoveTowards(Speed, targetSpeed, rate * dt);
            }
            else
            {
                Speed = Mathf.MoveTowards(Speed, 0f, CoastDeceleration * dt);
            }

            float distance = Speed * dt;
            if (Mathf.Abs(distance) <= 0.00001f) return;

            // Bicycle model naturally inverts heading rate when reversing (distance < 0)
            float steerRad = SteerAngle * Mathf.Deg2Rad;
            float deltaYawRad = (distance / Mathf.Max(0.8f, WheelbaseMeters)) * Mathf.Tan(steerRad);
            float deltaYawDeg = deltaYawRad * Mathf.Rad2Deg;

            float midYawRad = (YawDegrees + deltaYawDeg * 0.5f) * Mathf.Deg2Rad;
            Vector3 forward = new Vector3(Mathf.Sin(midYawRad), 0f, Mathf.Cos(midYawRad));

            YawDegrees = Mathf.Repeat(YawDegrees + deltaYawDeg, 360f);
            Position += forward * distance;
        }

        public void SetPosition(Vector3 position)
        {
            Position = position;
        }

        public void SetPose(Vector3 position, float yawDegrees)
        {
            Position = position;
            YawDegrees = Mathf.Repeat(yawDegrees, 360f);
        }

        public void ClampToMaxRadius()
        {
            Vector3 offset = Position - OriginPosition;
            offset.y = 0f;
            float dist = offset.magnitude;
            if (dist > MaxRadiusFromOrigin && dist > 0.0001f)
            {
                Vector3 clamped = OriginPosition + offset.normalized * MaxRadiusFromOrigin;
                Position = new Vector3(clamped.x, Position.y, clamped.z);
                Speed = 0f;
            }
        }

        public bool RegisterCollision(float impactSpeed)
        {
            bool registered = false;
            float absImpact = Mathf.Abs(impactSpeed);
            if (absImpact > SevereImpactSpeedThreshold && _collisionCooldownRemaining <= 0f)
            {
                CollisionCount++;
                float damageDelta = Mathf.Clamp(absImpact * 0.08f, 0.14f, 0.45f);
                DamageRatio = Mathf.Clamp01(DamageRatio + damageDelta);
                _collisionCooldownRemaining = CollisionCooldownSeconds;
                registered = true;
            }
            Speed = -Speed * 0.25f;
            return registered;
        }

        public ExternalParkAlignmentResult EvaluateAlignment(
            Vector3 targetSpotCenter,
            float targetYawDegrees,
            float lateralTolerance = DefaultLateralToleranceMeters,
            float angleToleranceDeg = DefaultAngleToleranceDegrees,
            float longitudinalTolerance = DefaultLongitudinalToleranceMeters)
        {
            float yawRad = targetYawDegrees * Mathf.Deg2Rad;
            Vector3 targetForward = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            Vector3 targetRight = new Vector3(Mathf.Cos(yawRad), 0f, -Mathf.Sin(yawRad));

            Vector3 delta = Position - targetSpotCenter;
            delta.y = 0f;

            float lateralError = Mathf.Abs(Vector3.Dot(delta, targetRight));
            float signedLongitudinalError = Vector3.Dot(delta, targetForward);
            float longitudinalError = Mathf.Abs(signedLongitudinalError);
            float angleError = Mathf.Abs(Mathf.DeltaAngle(YawDegrees, targetYawDegrees));

            float latScore = lateralTolerance > 0.0001f
                ? 1f - Mathf.Clamp01(lateralError / (lateralTolerance * 2.5f))
                : (lateralError <= 0.01f ? 1f : 0f);
            float angScore = angleToleranceDeg > 0.0001f
                ? 1f - Mathf.Clamp01(angleError / (angleToleranceDeg * 2.5f))
                : (angleError <= 0.5f ? 1f : 0f);
            float lonScore = longitudinalTolerance > 0.0001f
                ? 1f - Mathf.Clamp01(longitudinalError / (longitudinalTolerance * 2.5f))
                : (longitudinalError <= 0.05f ? 1f : 0f);

            float score01 = Mathf.Clamp01(latScore * 0.45f + angScore * 0.40f + lonScore * 0.15f);
            bool isAligned = lateralError <= lateralTolerance
                             && angleError <= angleToleranceDeg
                             && longitudinalError <= longitudinalTolerance;

            return new ExternalParkAlignmentResult(
                score01,
                lateralError,
                angleError,
                isAligned,
                longitudinalError,
                signedLongitudinalError);
        }

        public ParkingEvaluationResult ComputeEvaluation(
            StreetZone zone,
            CurbSpotQueryResult spot,
            VehicleArchetypeSO archetype,
            DriverProfileSO driver,
            bool vestEquipped,
            float rngPay,
            float rngInsult,
            float lateralTol = DefaultLateralToleranceMeters,
            float angleTolDeg = DefaultAngleToleranceDegrees,
            float longitudinalTol = DefaultLongitudinalToleranceMeters)
        {
            Vector3 targetCenter = Position;
            float targetYaw = YawDegrees;
            if (zone != null)
            {
                float centerMeters = (spot.StartMeters + spot.EndMeters) * 0.5f;
                targetCenter = zone.CurbMetersToWorld(centerMeters, 0f);
                targetYaw = zone.CurbOrigin.eulerAngles.y;
            }

            ExternalParkAlignmentResult alignment = EvaluateAlignment(
                targetCenter,
                targetYaw,
                lateralTol,
                angleTolDeg,
                longitudinalTol);

            bool crashed = IsMaxDamaged;
            float effectiveGap;
            if (alignment.IsAligned)
            {
                effectiveGap = Mathf.Max(
                    alignment.LateralErrorMeters,
                    alignment.AngleErrorDeg / 35f,
                    alignment.LongitudinalErrorMeters * 0.45f);
            }
            else
            {
                effectiveGap = Mathf.Max(
                    ParkingEvaluator.GoodMaxGapMeters + 0.35f,
                    alignment.LateralErrorMeters + alignment.LongitudinalErrorMeters * 0.5f);
            }

            int baseTip = archetype != null ? archetype.BaseTipAmount : 25;
            float vehicleTipMult = archetype != null ? archetype.BaseTipMultiplier : 1f;
            float driverTipMult = driver != null ? driver.TipMultiplier : 1f;
            float refusePayChance = driver != null ? driver.RefusePayChance : 0.05f;
            float insultChance = driver != null ? driver.InsultChance : 0.10f;

            return ParkingEvaluator.Evaluate(
                gapMeters: effectiveGap,
                collided: crashed,
                isIllegalZone: spot.IsIllegalZone,
                baseTip: baseTip,
                vehicleTipMult: vehicleTipMult,
                driverTipMult: driverTipMult,
                refusePayChance: refusePayChance,
                insultChance: insultChance,
                vestEquipped: vestEquipped,
                rngRoll01Pay: rngPay,
                rngRoll01Insult: rngInsult);
        }
    }
}
