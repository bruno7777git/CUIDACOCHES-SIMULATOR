using System;
using System.Collections.Generic;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Parking
{
    [Serializable]
    public struct CurbSegmentDef
    {
        public float StartMeters;
        public float EndMeters;
        public CurbZoneType ZoneType;

        public CurbSegmentDef(float startMeters, float endMeters, CurbZoneType zoneType)
        {
            StartMeters = startMeters;
            EndMeters = endMeters;
            ZoneType = zoneType;
        }
    }

    public readonly struct CurbSpotQueryResult
    {
        public readonly bool Fits;
        public readonly bool IsIllegalZone;
        public readonly float StartMeters;
        public readonly float EndMeters;
        public readonly float RearLimitMeters;
        public readonly CurbZoneType ZoneType;
        public readonly float ClearanceMeters;
        public readonly bool HasObstacleBehind;

        public CurbSpotQueryResult(
            bool fits,
            bool isIllegalZone,
            float startMeters,
            float endMeters,
            float rearLimitMeters,
            CurbZoneType zoneType,
            float clearanceMeters,
            bool hasObstacleBehind = false)
        {
            Fits = fits;
            IsIllegalZone = isIllegalZone;
            StartMeters = startMeters;
            EndMeters = endMeters;
            RearLimitMeters = rearLimitMeters;
            ZoneType = zoneType;
            ClearanceMeters = clearanceMeters;
            HasObstacleBehind = hasObstacleBehind;
        }
    }

    public sealed class CurbSpaceSolver
    {
        private struct CarInterval
        {
            public float Start;
            public float End;
            public bool IsParked;
        }

        private readonly List<CurbSegmentDef> _specialZones;
        private readonly Dictionary<string, CarInterval> _occupied = new Dictionary<string, CarInterval>();

        public float TotalLengthMeters { get; }

        public CurbSpaceSolver(float totalLengthMeters, IReadOnlyList<CurbSegmentDef> specialZones)
        {
            TotalLengthMeters = Math.Max(0f, totalLengthMeters);
            _specialZones = specialZones != null ? new List<CurbSegmentDef>(specialZones) : new List<CurbSegmentDef>();
        }

        public CurbSpotQueryResult EvaluateSpot(float aimCenterMeters, float vehicleLengthMeters, float minClearanceMeters = 0.25f)
        {
            if (vehicleLengthMeters <= 0f || vehicleLengthMeters > TotalLengthMeters)
            {
                return new CurbSpotQueryResult(false, false, 0f, 0f, 0f, CurbZoneType.LegalCurb, 0f);
            }

            float halfLen = vehicleLengthMeters * 0.5f;
            float clampedCenter = Math.Max(halfLen, Math.Min(TotalLengthMeters - halfLen, aimCenterMeters));

            float gapStart = 0f;
            float gapEnd = TotalLengthMeters;
            bool hasCarBehind = false;

            foreach (var kv in _occupied)
            {
                var interval = kv.Value;
                if (interval.End <= clampedCenter && interval.End > gapStart)
                {
                    gapStart = interval.End;
                    hasCarBehind = true;
                }
                else if (interval.Start >= clampedCenter && interval.Start < gapEnd)
                {
                    gapEnd = interval.Start;
                }
                else if (clampedCenter > interval.Start && clampedCenter < interval.End)
                {
                    return new CurbSpotQueryResult(false, false, clampedCenter - halfLen, clampedCenter + halfLen, interval.End, CurbZoneType.LegalCurb, 0f);
                }
            }

            float availableGap = gapEnd - gapStart;
            float requiredTotal = vehicleLengthMeters + (hasCarBehind ? minClearanceMeters : 0f) + (gapEnd < TotalLengthMeters ? minClearanceMeters : 0f);
            if (availableGap < requiredTotal)
            {
                var blockedZone = ResolveZoneType(clampedCenter - halfLen, clampedCenter + halfLen);
                return new CurbSpotQueryResult(false, blockedZone != CurbZoneType.LegalCurb, clampedCenter - halfLen, clampedCenter + halfLen, gapStart, blockedZone, 0f);
            }

            float minStart = gapStart + (hasCarBehind ? minClearanceMeters : 0f);
            float maxStart = gapEnd - vehicleLengthMeters - (gapEnd < TotalLengthMeters ? minClearanceMeters : 0f);
            float start = Math.Max(minStart, Math.Min(maxStart, clampedCenter - halfLen));
            float end = start + vehicleLengthMeters;
            float rearLimit = hasCarBehind ? gapStart : start;
            float clearance = availableGap - vehicleLengthMeters;

            CurbZoneType zoneType = ResolveZoneType(start, end);
            bool isIllegal = zoneType == CurbZoneType.Driveway || zoneType == CurbZoneType.NoParking;

            return new CurbSpotQueryResult(true, isIllegal, start, end, rearLimit, zoneType, clearance, hasCarBehind);
        }

        public bool TryReserveSpot(string carId, float startMeters, float endMeters)
        {
            if (string.IsNullOrEmpty(carId)) return false;
            if (startMeters < 0f || endMeters > TotalLengthMeters || endMeters <= startMeters) return false;

            foreach (var kv in _occupied)
            {
                if (kv.Key == carId) continue;
                if (IntervalsOverlap(startMeters, endMeters, kv.Value.Start, kv.Value.End))
                {
                    return false;
                }
            }

            _occupied[carId] = new CarInterval { Start = startMeters, End = endMeters, IsParked = false };
            return true;
        }

        public void ConfirmParked(string carId, float actualStartMeters, float actualEndMeters)
        {
            if (string.IsNullOrEmpty(carId) || actualEndMeters <= actualStartMeters) return;

            float clampedStart = Math.Max(0f, actualStartMeters);
            float clampedEnd = Math.Min(TotalLengthMeters, actualEndMeters);
            float originalLen = clampedEnd - clampedStart;

            foreach (var kv in _occupied)
            {
                if (kv.Key == carId) continue;
                var other = kv.Value;
                if (!IntervalsOverlap(clampedStart, clampedEnd, other.Start, other.End)) continue;

                if (clampedStart < other.Start)
                {
                    clampedEnd = other.Start;
                    clampedStart = Math.Max(0f, clampedEnd - originalLen);
                }
                else
                {
                    clampedStart = other.End;
                    clampedEnd = Math.Min(TotalLengthMeters, clampedStart + originalLen);
                }
            }

            if (clampedEnd <= clampedStart) return;

            _occupied[carId] = new CarInterval
            {
                Start = clampedStart,
                End = clampedEnd,
                IsParked = true
            };
        }

        public bool ReleaseCar(string carId)
        {
            if (string.IsNullOrEmpty(carId)) return false;
            return _occupied.Remove(carId);
        }

        public float ComputeRearGapMeters(string carId, float carRearEdgeMeters, float aimedSpotRearLimitMeters)
        {
            float closestBehindEnd = float.NegativeInfinity;

            foreach (var kv in _occupied)
            {
                if (kv.Key == carId) continue;
                if (kv.Value.End <= carRearEdgeMeters + 0.05f && kv.Value.End > closestBehindEnd)
                {
                    closestBehindEnd = kv.Value.End;
                }
            }

            float referenceRear = float.IsNegativeInfinity(closestBehindEnd)
                ? aimedSpotRearLimitMeters
                : closestBehindEnd;

            return carRearEdgeMeters - referenceRear;
        }

        private CurbZoneType ResolveZoneType(float start, float end)
        {
            CurbZoneType resolved = CurbZoneType.LegalCurb;
            for (int i = 0; i < _specialZones.Count; i++)
            {
                var z = _specialZones[i];
                if (!IntervalsOverlap(start, end, z.StartMeters, z.EndMeters)) continue;

                if (z.ZoneType == CurbZoneType.NoParking) return CurbZoneType.NoParking;
                if (z.ZoneType == CurbZoneType.Driveway) resolved = CurbZoneType.Driveway;
            }
            return resolved;
        }

        private static bool IntervalsOverlap(float aStart, float aEnd, float bStart, float bEnd)
        {
            return aStart < bEnd && bStart < aEnd;
        }
    }
}
