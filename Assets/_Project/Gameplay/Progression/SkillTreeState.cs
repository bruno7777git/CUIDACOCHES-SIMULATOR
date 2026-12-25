using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Data.Progression;

namespace Cuidacoches.Gameplay.Progression
{
    public sealed class SkillModifiers
    {
        public float TipMultiplier = 1f;
        public float MeleeDamageMultiplier = 1f;
        public float MaxHealthBonus = 0f;
        public float MoveSpeedMultiplier = 1f;
        public float StealthDetectionMultiplier = 1f;
        public float LossReduction = 0f;
        public bool AutoParkUnlocked = false;
        public float WindshieldScrubMultiplier = 1f;
        public float WindshieldInsultMultiplier = 1f;
        public float FoodPoisonMultiplier = 1f;
        public float HangoverResist = 0f;
        public int ScavengeBonus = 0;
        public int SocialShareBonus = 0;
        public int TrafficLightTipBonus = 0;
        public float KeyingSpeedMultiplier = 1f;
        public bool ClinicalEyeUnlocked = false;
    }

    public sealed class SkillTreeState
    {
        private readonly ProgressionState _progression;
        private readonly Dictionary<string, SkillNodeSO> _nodes = new Dictionary<string, SkillNodeSO>();
        private readonly HashSet<string> _unlocked = new HashSet<string>();

        public SkillModifiers Modifiers { get; private set; } = new SkillModifiers();
        public int UnlockedCount => _unlocked.Count;
        public IReadOnlyCollection<string> UnlockedSkillIds => _unlocked;
        public IReadOnlyCollection<SkillNodeSO> Nodes => _nodes.Values;

        public SkillTreeState(ProgressionState progression, SkillNodeSO[] nodes)
        {
            _progression = progression;
            if (nodes != null)
            {
                for (int i = 0; i < nodes.Length; i++)
                {
                    if (nodes[i] != null && !string.IsNullOrEmpty(nodes[i].SkillId))
                    {
                        _nodes[nodes[i].SkillId] = nodes[i];
                    }
                }
            }
            RecomputeModifiers();
        }

        public SkillNodeSO FindNode(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            return _nodes.TryGetValue(skillId, out var node) ? node : null;
        }

        public bool IsUnlocked(string skillId)
        {
            return !string.IsNullOrEmpty(skillId) && _unlocked.Contains(skillId);
        }

        public bool CanUnlock(string skillId)
        {
            var node = FindNode(skillId);
            if (node == null || IsUnlocked(skillId)) return false;
            if (_progression == null) return false;
            if (_progression.Level < node.RequiredLevel) return false;
            if (_progression.SkillPoints < node.CostPoints) return false;
            if (!string.IsNullOrEmpty(node.PrerequisiteSkillId) && !IsUnlocked(node.PrerequisiteSkillId)) return false;
            return true;
        }

        public bool TryUnlock(string skillId)
        {
            if (!CanUnlock(skillId)) return false;
            var node = FindNode(skillId);
            if (_progression != null && !_progression.TrySpendSkillPoints(node.CostPoints)) return false;
            _unlocked.Add(skillId);
            RecomputeModifiers();
            EventBus.Publish(new SkillUnlockedEvent(node.SkillId, node.Branch));
            return true;
        }

        public void RestoreUnlocked(IEnumerable<string> skillIds, bool publishEvents = false)
        {
            _unlocked.Clear();
            if (skillIds != null)
            {
                foreach (var skillId in skillIds)
                {
                    if (!_nodes.ContainsKey(skillId)) continue;
                    if (!_unlocked.Add(skillId)) continue;
                    if (publishEvents)
                    {
                        var node = _nodes[skillId];
                        EventBus.Publish(new SkillUnlockedEvent(node.SkillId, node.Branch));
                    }
                }
            }
            RecomputeModifiers();
        }

        public void Reset()
        {
            _unlocked.Clear();
            RecomputeModifiers();
        }

        private void RecomputeModifiers()
        {
            var modifiers = new SkillModifiers();
            foreach (var skillId in _unlocked)
            {
                if (!_nodes.TryGetValue(skillId, out var node) || node == null) continue;
                modifiers.TipMultiplier += node.TipMultiplierBonus;
                modifiers.MeleeDamageMultiplier += node.MeleeDamageMultiplierBonus;
                modifiers.MaxHealthBonus += node.MaxHealthBonus;
                modifiers.MoveSpeedMultiplier += node.MoveSpeedMultiplierBonus;
                modifiers.StealthDetectionMultiplier *= Mathf.Clamp(node.StealthDetectionMultiplier, 0.1f, 2f);
                modifiers.LossReduction = Mathf.Clamp01(modifiers.LossReduction + node.LossReductionBonus);
                modifiers.AutoParkUnlocked |= node.UnlocksAutoPark;

                switch (skillId)
                {
                    case "skill_fast_rag":
                        modifiers.WindshieldScrubMultiplier += 0.35f;
                        break;
                    case "skill_good_face":
                        modifiers.WindshieldInsultMultiplier *= 0.60f;
                        break;
                    case "skill_street_labia":
                        modifiers.SocialShareBonus += 10;
                        break;
                    case "skill_corner_shakedown":
                        modifiers.TrafficLightTipBonus += 8;
                        break;
                    case "skill_clinical_eye":
                        modifiers.ClinicalEyeUnlocked = true;
                        break;
                    case "skill_butt_hunter":
                        modifiers.ScavengeBonus += 1;
                        break;
                    case "skill_lead_stomach":
                        modifiers.FoodPoisonMultiplier *= 0.50f;
                        break;
                    case "skill_trained_liver":
                        modifiers.HangoverResist = Mathf.Clamp01(modifiers.HangoverResist + 0.35f);
                        break;
                    case "skill_surgeon_key":
                        modifiers.KeyingSpeedMultiplier += 0.35f;
                        break;
                }
            }
            Modifiers = modifiers;
        }
    }
}
