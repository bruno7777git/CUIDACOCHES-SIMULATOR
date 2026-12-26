using System;
using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Jobs
{
    public sealed class ActiveStreetJob
    {
        public StreetJobDefinition Definition { get; }
        public int Progress { get; internal set; }
        public int BlocksRemaining { get; internal set; }
        public StreetJobStatus Status { get; internal set; }
        public int AssignedDay { get; }
        public TimeBlock AssignedBlock { get; }

        public ActiveStreetJob(StreetJobDefinition definition, int assignedDay, TimeBlock assignedBlock)
        {
            Definition = definition;
            Progress = 0;
            BlocksRemaining = definition != null ? definition.ExpiresAfterBlocks : 1;
            Status = StreetJobStatus.Active;
            AssignedDay = assignedDay;
            AssignedBlock = assignedBlock;
        }
    }

    public sealed class StreetJobBoard
    {
        public const int MaxActiveJobs = 2;
        public const string JobCompletedMessageKey = "sms_job_completed";

        private readonly List<StreetJobDefinition> _catalog;
        private readonly List<ActiveStreetJob> _activeJobs = new List<ActiveStreetJob>();
        private readonly WalletSystem _wallet;
        private readonly System.Random _rng;

        private bool _hasLastRotation;
        private int _lastRotationDay;
        private TimeBlock _lastRotationBlock;

        public IReadOnlyList<ActiveStreetJob> ActiveJobs => _activeJobs;
        public ContactTrustState TrustState { get; }
        public int CompletedCount { get; private set; }
        public int ExpiredCount { get; private set; }

        public StreetJobBoard(
            IReadOnlyList<StreetJobDefinition> catalog,
            ContactTrustState trustState,
            WalletSystem wallet = null,
            int seed = 20261226)
        {
            _catalog = catalog != null ? new List<StreetJobDefinition>(catalog) : new List<StreetJobDefinition>();
            TrustState = trustState ?? new ContactTrustState();
            _wallet = wallet;
            _rng = new System.Random(seed);
        }

        public static float GetTrustRewardMultiplier(int trustValue)
        {
            switch (ContactTrustState.GetTierForValue(trustValue))
            {
                case ContactTrustTier.InnerCircle: return 1.35f;
                case ContactTrustTier.Trusted: return 1.20f;
                case ContactTrustTier.Known: return 1.10f;
                default: return 1.00f;
            }
        }

        public IReadOnlyList<ActiveStreetJob> RotateOnTimeBlock(int dayNumber, TimeBlock block)
        {
            var assigned = new List<ActiveStreetJob>();
            if (_hasLastRotation && _lastRotationDay == dayNumber && _lastRotationBlock == block)
            {
                return assigned;
            }

            _hasLastRotation = true;
            _lastRotationDay = dayNumber;
            _lastRotationBlock = block;

            var expiredJobIds = new HashSet<string>();
            for (int i = _activeJobs.Count - 1; i >= 0; i--)
            {
                var job = _activeJobs[i];
                job.BlocksRemaining--;
                if (job.BlocksRemaining <= 0)
                {
                    job.Status = StreetJobStatus.Expired;
                    _activeJobs.RemoveAt(i);
                    ExpiredCount++;
                    if (job.Definition != null && !string.IsNullOrEmpty(job.Definition.JobId))
                    {
                        expiredJobIds.Add(job.Definition.JobId);
                    }
                    EventBus.Publish(new StreetJobUpdatedEvent(
                        job.Definition.JobId,
                        job.Definition.ContactId,
                        job.Progress,
                        job.Definition.TargetCount,
                        "Expired"));
                }
            }

            while (_activeJobs.Count < MaxActiveJobs)
            {
                var candidate = PickNextCandidate(expiredJobIds);
                if (candidate == null) break;

                var activeJob = new ActiveStreetJob(candidate, dayNumber, block);
                _activeJobs.Add(activeJob);
                assigned.Add(activeJob);

                EventBus.Publish(new StreetJobUpdatedEvent(
                    candidate.JobId,
                    candidate.ContactId,
                    0,
                    candidate.TargetCount,
                    "Assigned"));
                EventBus.Publish(new PhoneMessageReceivedEvent(
                    TrustState.GetDisplayName(candidate.ContactId),
                    candidate.MessageKey));
            }

            return assigned;
        }

        public bool ForceAssign(string jobId, int dayNumber = 1, TimeBlock block = TimeBlock.Morning)
        {
            if (string.IsNullOrEmpty(jobId) || _activeJobs.Count >= MaxActiveJobs) return false;
            if (IsJobActive(jobId)) return false;

            StreetJobDefinition found = null;
            for (int i = 0; i < _catalog.Count; i++)
            {
                if (_catalog[i] != null && _catalog[i].JobId == jobId)
                {
                    found = _catalog[i];
                    break;
                }
            }
            if (found == null) return false;

            var activeJob = new ActiveStreetJob(found, dayNumber, block);
            _activeJobs.Add(activeJob);

            EventBus.Publish(new StreetJobUpdatedEvent(
                found.JobId,
                found.ContactId,
                0,
                found.TargetCount,
                "Assigned"));
            EventBus.Publish(new PhoneMessageReceivedEvent(
                TrustState.GetDisplayName(found.ContactId),
                found.MessageKey));
            return true;
        }

        public IReadOnlyList<ActiveStreetJob> ReportProgress(
            StreetJobObjectiveType type,
            int amount = 1,
            string zoneId = null,
            bool isIllegalZone = false,
            bool bribeAccepted = false)
        {
            var completed = new List<ActiveStreetJob>();
            if (amount <= 0) return completed;

            var snapshot = _activeJobs.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                var job = snapshot[i];
                if (job.Status != StreetJobStatus.Active) continue;

                var def = job.Definition;
                if (def.ObjectiveType != type) continue;
                if (!string.IsNullOrEmpty(def.TargetZoneId) &&
                    !string.Equals(def.TargetZoneId, zoneId, StringComparison.Ordinal))
                {
                    continue;
                }
                if (def.RequireIllegalZone && !isIllegalZone) continue;
                if (def.RequireAcceptedBribe && !bribeAccepted) continue;

                job.Progress = Mathf.Min(def.TargetCount, job.Progress + amount);
                if (job.Progress < def.TargetCount)
                {
                    EventBus.Publish(new StreetJobUpdatedEvent(
                        def.JobId,
                        def.ContactId,
                        job.Progress,
                        def.TargetCount,
                        "Progressed"));
                    continue;
                }

                job.Status = StreetJobStatus.Completed;
                _activeJobs.Remove(job);

                int trustBefore = TrustState.GetTrust(def.ContactId);
                int finalCash = Mathf.RoundToInt(def.RewardCash * GetTrustRewardMultiplier(trustBefore));
                if (finalCash > 0)
                {
                    _wallet?.AddMoney(finalCash, TransactionSource.WorkerIncome);
                }

                int newTrust = TrustState.AddTrust(def.ContactId, def.RewardTrust);
                CompletedCount++;
                completed.Add(job);

                EventBus.Publish(new StreetJobCompletedEvent(
                    def.JobId,
                    def.ContactId,
                    finalCash,
                    def.RewardXp,
                    newTrust));
                EventBus.Publish(new PhoneMessageReceivedEvent(
                    TrustState.GetDisplayName(def.ContactId),
                    JobCompletedMessageKey));
            }

            return completed;
        }

        private StreetJobDefinition PickNextCandidate(HashSet<string> excludedJobIds = null)
        {
            var preferred = new List<StreetJobDefinition>();
            var fallback = new List<StreetJobDefinition>();

            for (int i = 0; i < _catalog.Count; i++)
            {
                var def = _catalog[i];
                if (def == null) continue;
                if (IsJobActive(def.JobId)) continue;
                if (excludedJobIds != null && excludedJobIds.Contains(def.JobId)) continue;
                if (def.MinTrust > TrustState.GetTrust(def.ContactId)) continue;

                if (IsContactActive(def.ContactId))
                {
                    fallback.Add(def);
                }
                else
                {
                    preferred.Add(def);
                }
            }

            var pool = preferred.Count > 0 ? preferred : fallback;
            if (pool.Count == 0) return null;
            return pool[_rng.Next(pool.Count)];
        }

        private bool IsJobActive(string jobId)
        {
            for (int i = 0; i < _activeJobs.Count; i++)
            {
                if (_activeJobs[i].Definition.JobId == jobId) return true;
            }
            return false;
        }

        private bool IsContactActive(string contactId)
        {
            for (int i = 0; i < _activeJobs.Count; i++)
            {
                if (_activeJobs[i].Definition.ContactId == contactId) return true;
            }
            return false;
        }
    }
}
