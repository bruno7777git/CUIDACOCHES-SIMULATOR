using System;
using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Parking
{
    public sealed class ClampRecord
    {
        public string CarId { get; }
        public string ZoneId { get; }
        public Vector3 Position { get; }
        public ClampPhase Phase { get; internal set; }
        public float RemainingWarningSeconds { get; internal set; }
        public LockpickMinigameLogic ActiveSawLogic { get; internal set; }
        public ClampResolutionMethod? ResolvedBy { get; internal set; }

        public ClampRecord(string carId, string zoneId, Vector3 position, float warningWindowSeconds)
        {
            CarId = carId ?? string.Empty;
            ZoneId = zoneId ?? string.Empty;
            Position = position;
            Phase = ClampPhase.Warning;
            RemainingWarningSeconds = Mathf.Max(0f, warningWindowSeconds);
        }
    }

    public struct ClampResolutionResult
    {
        public bool Success;
        public ClampResolutionMethod Method;
        public string CarId;
        public string ZoneId;
        public string DroppedItemId;
        public bool EmittedCrime;
        public bool TriggeredAlarm;
        public int CashPaid;
    }

    public sealed class MunicipalClampState
    {
        public const string ClampIronItemId = "item_clamp_iron";
        public const int ClampIronSellValue = 35;
        public const int SweetTalkFallbackCost = 20;
        public const float SweetTalkBaseChance = 0.50f;
        public const int ClampLockpickPins = 2;
        public const float ClampLockpickGreenZone = 0.28f;
        public const float ClampLockpickSpeed = 0.95f;

        private readonly List<ClampRecord> _records = new List<ClampRecord>();
        private readonly List<string> _pendingDroppedItemIds = new List<string>();
        private readonly System.Random _rng;

        public IReadOnlyList<ClampRecord> Records => _records;
        public IReadOnlyList<string> PendingDroppedItemIds => _pendingDroppedItemIds;

        public int ActiveWarningCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _records.Count; i++)
                {
                    if (_records[i].Phase == ClampPhase.Warning) count++;
                }
                return count;
            }
        }

        public int ActiveClampedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _records.Count; i++)
                {
                    if (_records[i].Phase == ClampPhase.Clamped) count++;
                }
                return count;
            }
        }

        public MunicipalClampState(int rngSeed = 20261226)
        {
            _rng = new System.Random(rngSeed);
        }

        public ClampRecord StartWarning(
            string carId,
            string zoneId,
            Vector3 position,
            float warningWindowSeconds = DoubleParkPolicy.WarningWindowSeconds)
        {
            if (string.IsNullOrEmpty(carId)) return null;

            var existing = FindRecordIndex(carId);
            if (existing >= 0)
            {
                var rec = _records[existing];
                if (rec.Phase == ClampPhase.Warning || rec.Phase == ClampPhase.Clamped)
                {
                    return rec;
                }
                _records.RemoveAt(existing);
            }

            var created = new ClampRecord(carId, zoneId, position, warningWindowSeconds);
            _records.Add(created);
            return created;
        }

        public IReadOnlyList<ClampRecord> Tick(float deltaTime)
        {
            var newlyClamped = new List<ClampRecord>();
            if (deltaTime <= 0f) return newlyClamped;

            for (int i = 0; i < _records.Count; i++)
            {
                var rec = _records[i];
                if (rec.Phase != ClampPhase.Warning) continue;

                rec.RemainingWarningSeconds -= deltaTime;
                if (rec.RemainingWarningSeconds <= 0f)
                {
                    rec.RemainingWarningSeconds = 0f;
                    rec.Phase = ClampPhase.Clamped;
                    newlyClamped.Add(rec);
                }
            }

            return newlyClamped;
        }

        public ClampRecord GetRecord(string carId)
        {
            int idx = FindRecordIndex(carId);
            return idx >= 0 ? _records[idx] : null;
        }

        public ClampResolutionResult TryResolveSweetTalk(
            string carId,
            int caboSosaTrust,
            bool zoneProtected,
            float roll01Override = -1f,
            WalletSystem wallet = null)
        {
            var result = new ClampResolutionResult
            {
                Method = ClampResolutionMethod.SweetTalk,
                CarId = carId ?? string.Empty
            };

            var rec = GetRecord(carId);
            if (rec == null || (rec.Phase != ClampPhase.Warning && rec.Phase != ClampPhase.Clamped))
            {
                return result;
            }

            result.ZoneId = rec.ZoneId;
            float chance = Mathf.Clamp(
                SweetTalkBaseChance + Mathf.Clamp01(caboSosaTrust / 100f) * 0.30f + (zoneProtected ? 0.20f : 0f),
                0.15f,
                0.95f);
            float roll = roll01Override >= 0f ? roll01Override : (float)_rng.NextDouble();

            if (roll < chance)
            {
                rec.Phase = ClampPhase.Resolved;
                rec.ResolvedBy = ClampResolutionMethod.SweetTalk;
                rec.ActiveSawLogic = null;
                result.Success = true;
                return result;
            }

            if (wallet != null && wallet.TrySpend(SweetTalkFallbackCost, TransactionSource.PoliceFine))
            {
                rec.Phase = ClampPhase.Resolved;
                rec.ResolvedBy = ClampResolutionMethod.SweetTalk;
                rec.ActiveSawLogic = null;
                result.Success = true;
                result.CashPaid = SweetTalkFallbackCost;
                return result;
            }

            return result;
        }

        public ClampResolutionResult TryResolveValetReposition(string carId)
        {
            var result = new ClampResolutionResult
            {
                Method = ClampResolutionMethod.ValetReposition,
                CarId = carId ?? string.Empty
            };

            var rec = GetRecord(carId);
            if (rec == null || rec.Phase != ClampPhase.Warning)
            {
                if (rec != null) result.ZoneId = rec.ZoneId;
                return result;
            }

            rec.Phase = ClampPhase.Resolved;
            rec.ResolvedBy = ClampResolutionMethod.ValetReposition;
            rec.ActiveSawLogic = null;

            result.ZoneId = rec.ZoneId;
            result.Success = true;
            return result;
        }

        public LockpickMinigameLogic BeginSawClamp(
            string carId,
            int pins = ClampLockpickPins,
            float greenZone = ClampLockpickGreenZone,
            float speed = ClampLockpickSpeed)
        {
            var rec = GetRecord(carId);
            if (rec == null || rec.Phase != ClampPhase.Clamped) return null;

            if (rec.ActiveSawLogic == null)
            {
                rec.ActiveSawLogic = new LockpickMinigameLogic(pins, greenZone, speed);
            }
            return rec.ActiveSawLogic;
        }

        public ClampResolutionResult ResolveSawClampStrike(
            string carId,
            bool hasWitness,
            InventoryBag inventory = null,
            ItemSO clampIronAsset = null)
        {
            var result = new ClampResolutionResult
            {
                Method = ClampResolutionMethod.SawClamp,
                CarId = carId ?? string.Empty
            };

            var rec = GetRecord(carId);
            if (rec == null || rec.Phase != ClampPhase.Clamped || rec.ActiveSawLogic == null)
            {
                if (rec != null) result.ZoneId = rec.ZoneId;
                return result;
            }

            result.ZoneId = rec.ZoneId;
            var strike = rec.ActiveSawLogic.TryStrikePin();

            if (strike.Completed)
            {
                rec.Phase = ClampPhase.Resolved;
                rec.ResolvedBy = ClampResolutionMethod.SawClamp;
                rec.ActiveSawLogic = null;

                bool addedToInventory = clampIronAsset != null && inventory != null && inventory.TryAdd(clampIronAsset, 1);
                if (!addedToInventory)
                {
                    _pendingDroppedItemIds.Add(ClampIronItemId);
                }

                result.Success = true;
                result.DroppedItemId = ClampIronItemId;
                result.EmittedCrime = hasWitness;
                return result;
            }

            if (strike.Failed)
            {
                rec.ActiveSawLogic = null;
                result.TriggeredAlarm = strike.TriggeredAlarm;
                return result;
            }

            return result;
        }

        public bool CancelRecord(string carId)
        {
            int idx = FindRecordIndex(carId);
            if (idx < 0) return false;

            _records[idx].ActiveSawLogic = null;
            _records.RemoveAt(idx);
            return true;
        }

        public List<string> DrainPendingDroppedItemIds()
        {
            var drained = new List<string>(_pendingDroppedItemIds);
            _pendingDroppedItemIds.Clear();
            return drained;
        }

        public void ClearResolved()
        {
            for (int i = _records.Count - 1; i >= 0; i--)
            {
                if (_records[i].Phase == ClampPhase.Resolved)
                {
                    _records.RemoveAt(i);
                }
            }
        }

        private int FindRecordIndex(string carId)
        {
            if (string.IsNullOrEmpty(carId)) return -1;
            for (int i = 0; i < _records.Count; i++)
            {
                if (string.Equals(_records[i].CarId, carId, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
