using UnityEngine;

namespace Cuidacoches.Gameplay.Jobs
{
    public sealed class StreetJobDefinition
    {
        public string JobId { get; }
        public string ContactId { get; }
        public StreetJobObjectiveType ObjectiveType { get; }
        public int TargetCount { get; }
        public int RewardCash { get; }
        public int RewardXp { get; }
        public int RewardTrust { get; }
        public int ExpiresAfterBlocks { get; }
        public int MinTrust { get; }
        public string TargetZoneId { get; }
        public string MessageKey { get; }
        public bool RequireIllegalZone { get; }
        public bool RequireAcceptedBribe { get; }

        public StreetJobDefinition(
            string jobId,
            string contactId,
            StreetJobObjectiveType objectiveType,
            int targetCount,
            int rewardCash,
            int rewardXp,
            int rewardTrust,
            int expiresAfterBlocks = 2,
            int minTrust = 0,
            string messageKey = null,
            string targetZoneId = null,
            bool requireIllegalZone = false,
            bool requireAcceptedBribe = false)
        {
            JobId = jobId ?? string.Empty;
            ContactId = contactId ?? string.Empty;
            ObjectiveType = objectiveType;
            TargetCount = Mathf.Max(1, targetCount);
            RewardCash = Mathf.Max(0, rewardCash);
            RewardXp = Mathf.Max(0, rewardXp);
            RewardTrust = Mathf.Max(0, rewardTrust);
            ExpiresAfterBlocks = Mathf.Max(1, expiresAfterBlocks);
            MinTrust = Mathf.Clamp(minTrust, 0, 100);
            TargetZoneId = string.IsNullOrEmpty(targetZoneId) ? null : targetZoneId;
            MessageKey = messageKey ?? string.Empty;
            RequireIllegalZone = requireIllegalZone;
            RequireAcceptedBribe = requireAcceptedBribe;
        }
    }
}
