using System;
using System.Collections.Generic;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Jobs;

namespace Cuidacoches.Gameplay.Crime
{
    public struct TipoffDecision
    {
        public bool ShouldSend;
        public string ZoneId;
        public int TrustLevel;
        public bool ViaProtectionLedger;
        public string MessageKey;
    }

    public sealed class CorruptCopTipoffLogic
    {
        public const string PoliceRaidEventId = "event_police_raid";
        public const int MinTrustForTipoff = ContactTrustState.KnownThreshold;
        public const string TipoffMessageKey = "sms_cabo_sosa_raid_tipoff";

        private readonly HashSet<string> _sentKeys = new HashSet<string>(StringComparer.Ordinal);

        public TipoffDecision EvaluateRaidTipoff(
            string eventId,
            string zoneId,
            int caboSosaTrust,
            BribeLedger ledger,
            int dayNumber,
            TimeBlock block)
        {
            var decision = new TipoffDecision
            {
                ZoneId = zoneId ?? string.Empty,
                TrustLevel = caboSosaTrust
            };

            if (!string.Equals(eventId, PoliceRaidEventId, StringComparison.Ordinal))
            {
                return decision;
            }

            string key = $"{dayNumber}|{(int)block}|{zoneId ?? string.Empty}";
            if (_sentKeys.Contains(key))
            {
                return decision;
            }

            bool trustQualifies = caboSosaTrust >= MinTrustForTipoff;
            bool ledgerQualifies = ledger != null &&
                ((!string.IsNullOrEmpty(zoneId) && ledger.IsZoneProtected(zoneId)) ||
                 ledger.GetProtectedZoneCount() > 0);

            if (!trustQualifies && !ledgerQualifies)
            {
                return decision;
            }

            _sentKeys.Add(key);
            decision.ShouldSend = true;
            decision.ViaProtectionLedger = !trustQualifies;
            decision.MessageKey = TipoffMessageKey;
            return decision;
        }

        public void ResetCooldowns()
        {
            _sentKeys.Clear();
        }
    }
}
