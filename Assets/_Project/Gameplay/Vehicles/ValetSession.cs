using System;
using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Vehicles
{
    public sealed class ValetSession
    {
        private readonly Vector3 _ownerPosition;
        private readonly float _maxRadiusMeters;
        private readonly int _baseValetTip;
        private readonly bool _hasAshtrayLoot;
        private readonly int _ashtrayCash;

        public bool AshtrayLooted { get; private set; }
        public bool CaughtStealing { get; private set; }
        public bool IsStolen { get; private set; }

        public ValetSession(
            Vector3 ownerPosition,
            float maxRadiusMeters,
            int baseValetTip,
            bool hasAshtrayLoot,
            int ashtrayCash)
        {
            _ownerPosition = ownerPosition;
            _maxRadiusMeters = Math.Max(10f, maxRadiusMeters);
            _baseValetTip = Math.Max(0, baseValetTip);
            _hasAshtrayLoot = hasAshtrayLoot;
            _ashtrayCash = Math.Max(0, ashtrayCash);
        }

        public bool TryLootAshtray(bool ownerHasLineOfSight, out int stolenCash, out bool caught)
        {
            stolenCash = 0;
            caught = false;

            if (!_hasAshtrayLoot || AshtrayLooted || IsStolen)
            {
                return false;
            }

            AshtrayLooted = true;
            stolenCash = _ashtrayCash;
            if (ownerHasLineOfSight)
            {
                CaughtStealing = true;
                caught = true;
            }
            return true;
        }

        public bool EvaluateDistanceAndTriggerTheft(Vector3 carPosition)
        {
            if (IsStolen) return false;
            if (Vector3.Distance(_ownerPosition, carPosition) > _maxRadiusMeters)
            {
                IsStolen = true;
                return true;
            }
            return false;
        }

        public int ComputeDeliveryTip(ParkingGrade grade, float damageRatio)
        {
            if (CaughtStealing || IsStolen || grade == ParkingGrade.Crashed)
            {
                return 0;
            }

            float gradeMult = grade switch
            {
                ParkingGrade.Millimetric => 1.5f,
                ParkingGrade.Good => 1.15f,
                _ => 0.7f
            };

            float clampedDamage = Math.Max(0f, Math.Min(1f, damageRatio));
            float damageMult = 1f - clampedDamage * 0.7f;
            return Math.Max(1, (int)Math.Round(_baseValetTip * gradeMult * damageMult));
        }
    }
}
