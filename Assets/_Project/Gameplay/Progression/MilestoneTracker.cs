using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;

namespace Cuidacoches.Gameplay.Progression
{
    public sealed class MilestoneTracker
    {
        private readonly Dictionary<string, MilestoneSO> _definitions = new Dictionary<string, MilestoneSO>();
        private readonly Dictionary<string, int> _progress = new Dictionary<string, int>();
        private readonly HashSet<string> _completed = new HashSet<string>();
        private readonly HashSet<StartingTraitId> _unlockedTraits = new HashSet<StartingTraitId>();

        public IReadOnlyCollection<string> CompletedIds => _completed;
        public IReadOnlyCollection<StartingTraitId> UnlockedTraits => _unlockedTraits;
        public IReadOnlyCollection<string> AllIds => _definitions.Keys;
        public IReadOnlyDictionary<string, int> ProgressById => _progress;
        public int Count => _completed.Count;

        public MilestoneTracker(MilestoneSO[] definitions)
        {
            if (definitions == null) return;
            for (int i = 0; i < definitions.Length; i++)
            {
                if (definitions[i] != null && !string.IsNullOrEmpty(definitions[i].MilestoneId))
                {
                    _definitions[definitions[i].MilestoneId] = definitions[i];
                }
            }
        }

        public MilestoneSO FindDefinition(string milestoneId)
        {
            if (string.IsNullOrEmpty(milestoneId)) return null;
            return _definitions.TryGetValue(milestoneId, out var def) ? def : null;
        }

        public int GetProgress(string milestoneId)
        {
            return !string.IsNullOrEmpty(milestoneId) && _progress.TryGetValue(milestoneId, out var value) ? value : 0;
        }

        public bool IsCompleted(string milestoneId)
        {
            return !string.IsNullOrEmpty(milestoneId) && _completed.Contains(milestoneId);
        }

        public void SetProgress(string milestoneId, int value)
        {
            var def = FindDefinition(milestoneId);
            if (def == null) return;
            _progress[milestoneId] = Mathf.Max(0, value);
            if (_completed.Contains(milestoneId)) return;
            if (_progress[milestoneId] < Mathf.Max(1, def.TargetValue)) return;

            _completed.Add(milestoneId);
            if (def.UnlocksTrait != StartingTraitId.None) _unlockedTraits.Add(def.UnlocksTrait);
            EventBus.Publish(new MilestoneCompletedEvent(milestoneId, def.TitleKey, def.UnlocksTrait));
        }

        public void AddProgress(string milestoneId, int delta)
        {
            SetProgress(milestoneId, GetProgress(milestoneId) + Mathf.Max(0, delta));
        }

        public void RestoreCompleted(IEnumerable<string> completedIds)
        {
            _progress.Clear();
            _completed.Clear();
            _unlockedTraits.Clear();
            if (completedIds == null) return;
            foreach (var milestoneId in completedIds)
            {
                var def = FindDefinition(milestoneId);
                if (def == null) continue;
                _completed.Add(milestoneId);
                _progress[milestoneId] = Mathf.Max(1, def.TargetValue);
                if (def.UnlocksTrait != StartingTraitId.None) _unlockedTraits.Add(def.UnlocksTrait);
            }
        }

        public void RestoreProgress(IEnumerable<KeyValuePair<string, int>> progressEntries)
        {
            if (progressEntries == null) return;
            foreach (var entry in progressEntries)
            {
                if (string.IsNullOrEmpty(entry.Key) || entry.Value <= 0) continue;
                var def = FindDefinition(entry.Key);
                if (def == null) continue;
                if (_completed.Contains(entry.Key)) continue;
                int maxIncomplete = Mathf.Max(0, Mathf.Max(1, def.TargetValue) - 1);
                int clamped = Mathf.Clamp(entry.Value, 0, maxIncomplete);
                if (clamped > 0) _progress[entry.Key] = clamped;
            }
        }
    }
}
