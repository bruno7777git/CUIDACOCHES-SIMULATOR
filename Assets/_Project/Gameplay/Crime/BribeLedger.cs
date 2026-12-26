using System;
using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Jobs;

namespace Cuidacoches.Gameplay.Crime
{
    public sealed class ZoneProtectionRecord
    {
        public string ZoneId { get; }
        public int BlocksRemaining { get; internal set; }
        public int LastPaidAmount { get; internal set; }

        public ZoneProtectionRecord(string zoneId, int blocksRemaining, int lastPaidAmount)
        {
            ZoneId = zoneId;
            BlocksRemaining = blocksRemaining;
            LastPaidAmount = lastPaidAmount;
        }
    }

    public sealed class BribeLedger
    {
        public const int BaseProtectionCost = 45;
        public const int MinProtectionCost = 10;
        public const float ProtectedHeatMultiplier = 0.45f;
        public const float ProtectedInspectorRiskMultiplier = 0.35f;
        public const int DefaultProtectionDurationBlocks = 3;
        public const int MaxProtectionDurationBlocks = 6;

        private readonly Dictionary<string, ZoneProtectionRecord> _records = new Dictionary<string, ZoneProtectionRecord>(StringComparer.Ordinal);

        private bool _hasLastTick;
        private int _lastTickDay;
        private TimeBlock _lastTickBlock;

        public int CalculateProtectionCost(int caboSosaTrust)
        {
            float discount;
            switch (ContactTrustState.GetTierForValue(caboSosaTrust))
            {
                case ContactTrustTier.InnerCircle: discount = 0.35f; break;
                case ContactTrustTier.Trusted: discount = 0.20f; break;
                case ContactTrustTier.Known: discount = 0.10f; break;
                default: discount = 0f; break;
            }
            return Mathf.Max(MinProtectionCost, Mathf.RoundToInt(BaseProtectionCost * (1f - discount)));
        }

        public bool TryPayProtection(
            string zoneId,
            WalletSystem wallet,
            int caboSosaTrust,
            int durationBlocks = DefaultProtectionDurationBlocks,
            int customCost = -1)
        {
            if (string.IsNullOrEmpty(zoneId) || wallet == null) return false;

            int cost = customCost > 0 ? customCost : CalculateProtectionCost(caboSosaTrust);
            if (!wallet.TrySpend(cost, TransactionSource.PoliceFine)) return false;

            int addBlocks = Mathf.Max(1, durationBlocks);
            if (_records.TryGetValue(zoneId, out var existing))
            {
                existing.BlocksRemaining = Mathf.Min(MaxProtectionDurationBlocks, existing.BlocksRemaining + addBlocks);
                existing.LastPaidAmount = cost;
            }
            else
            {
                _records[zoneId] = new ZoneProtectionRecord(zoneId, Mathf.Min(MaxProtectionDurationBlocks, addBlocks), cost);
            }
            return true;
        }

        public bool IsZoneProtected(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return false;
            return _records.TryGetValue(zoneId, out var record) && record.BlocksRemaining > 0;
        }

        public int GetRemainingBlocks(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return 0;
            return _records.TryGetValue(zoneId, out var record) ? Mathf.Max(0, record.BlocksRemaining) : 0;
        }

        public int GetProtectedZoneCount()
        {
            int count = 0;
            foreach (var kvp in _records)
            {
                if (kvp.Value.BlocksRemaining > 0) count++;
            }
            return count;
        }

        public float GetMinorHeatMultiplier(string zoneId)
        {
            return IsZoneProtected(zoneId) ? ProtectedHeatMultiplier : 1f;
        }

        public float GetInspectorRiskMultiplier(string zoneId)
        {
            return IsZoneProtected(zoneId) ? ProtectedInspectorRiskMultiplier : 1f;
        }

        public void TickTimeBlock(int dayNumber, TimeBlock block)
        {
            if (_hasLastTick && _lastTickDay == dayNumber && _lastTickBlock == block) return;
            _hasLastTick = true;
            _lastTickDay = dayNumber;
            _lastTickBlock = block;

            var expired = new List<string>();
            foreach (var kvp in _records)
            {
                kvp.Value.BlocksRemaining--;
                if (kvp.Value.BlocksRemaining <= 0)
                {
                    expired.Add(kvp.Key);
                }
            }

            for (int i = 0; i < expired.Count; i++)
            {
                _records.Remove(expired[i]);
            }
        }

        public void GrantProtectionDirect(string zoneId, int durationBlocks, int paidAmount = 0)
        {
            if (string.IsNullOrEmpty(zoneId)) return;
            int clamped = Mathf.Clamp(durationBlocks, 1, MaxProtectionDurationBlocks);
            if (_records.TryGetValue(zoneId, out var existing))
            {
                existing.BlocksRemaining = Mathf.Clamp(Mathf.Max(existing.BlocksRemaining, clamped), 1, MaxProtectionDurationBlocks);
                if (paidAmount > 0) existing.LastPaidAmount = paidAmount;
            }
            else
            {
                _records[zoneId] = new ZoneProtectionRecord(zoneId, clamped, Mathf.Max(0, paidAmount));
            }
        }

        public void ClearAll()
        {
            _records.Clear();
            _hasLastTick = false;
        }

        public List<ZoneProtectionRecord> ExportSnapshot()
        {
            var list = new List<ZoneProtectionRecord>(_records.Count);
            foreach (var kvp in _records)
            {
                if (kvp.Value != null && kvp.Value.BlocksRemaining > 0)
                {
                    list.Add(new ZoneProtectionRecord(kvp.Value.ZoneId, kvp.Value.BlocksRemaining, kvp.Value.LastPaidAmount));
                }
            }
            return list;
        }

        public void RestoreSnapshot(IReadOnlyList<ZoneProtectionRecord> snapshot)
        {
            _records.Clear();
            _hasLastTick = false;
            if (snapshot == null) return;
            for (int i = 0; i < snapshot.Count; i++)
            {
                var rec = snapshot[i];
                if (rec == null || string.IsNullOrEmpty(rec.ZoneId) || rec.BlocksRemaining <= 0) continue;
                GrantProtectionDirect(rec.ZoneId, rec.BlocksRemaining, rec.LastPaidAmount);
            }
        }
    }
}
