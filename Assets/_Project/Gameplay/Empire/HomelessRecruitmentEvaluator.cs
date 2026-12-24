using System.Collections.Generic;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Empire
{
    public readonly struct RecruitmentOfferResult
    {
        public readonly bool Accepted;
        public readonly WorkerRecord Worker;
        public readonly string BarkKey;
        public readonly float CooldownUntil;

        public RecruitmentOfferResult(bool accepted, WorkerRecord worker, string barkKey, float cooldownUntil)
        {
            Accepted = accepted;
            Worker = worker;
            BarkKey = barkKey;
            CooldownUntil = cooldownUntil;
        }
    }

    /// <summary>
    /// Decide si un indigente acepta trabajar: ~45% manda a cagar con bark callejero y queda
    /// en cooldown; el resto acepta con una personalidad oculta estable por NPC.
    /// </summary>
    public sealed class HomelessRecruitmentEvaluator
    {
        public const float RefusalThreshold = 0.45f;
        public const float RefusalCooldownHours = 2f;
        public const string AcceptBarkKey = "bark_homeless_accept";
        public const string CooldownBarkKey = "bark_homeless_cooldown";

        private static readonly string[] RefusalBarkKeys =
        {
            "bark_homeless_refuse_1",
            "bark_homeless_refuse_2",
            "bark_homeless_refuse_3"
        };

        private readonly Dictionary<string, float> _cooldownUntilByNpc = new Dictionary<string, float>();

        public bool IsOnCooldown(string npcId, float currentGameTime)
        {
            if (string.IsNullOrEmpty(npcId)) return false;
            if (!_cooldownUntilByNpc.TryGetValue(npcId, out float until)) return false;
            return currentGameTime < until;
        }

        public RecruitmentOfferResult EvaluateOffer(string npcId, float roll01, float currentGameTime)
        {
            string id = string.IsNullOrEmpty(npcId) ? "homeless_unknown" : npcId;
            if (IsOnCooldown(id, currentGameTime))
            {
                _cooldownUntilByNpc.TryGetValue(id, out float until);
                return new RecruitmentOfferResult(false, null, CooldownBarkKey, until);
            }

            if (roll01 < RefusalThreshold)
            {
                float until = currentGameTime + RefusalCooldownHours;
                _cooldownUntilByNpc[id] = until;
                string bark = RefusalBarkKeys[StableHash(id) % RefusalBarkKeys.Length];
                return new RecruitmentOfferResult(false, null, bark, until);
            }

            _cooldownUntilByNpc.Remove(id);
            var worker = new WorkerRecord
            {
                WorkerId = id,
                Personality = PickPersonality(id),
                CommissionCut = WorkerRecord.DefaultCommissionCut,
                Loyalty = WorkerRecord.DefaultLoyalty,
                WorkState = WorkerWorkState.Idle
            };
            return new RecruitmentOfferResult(true, worker, AcceptBarkKey, 0f);
        }

        public void ResetCooldowns()
        {
            _cooldownUntilByNpc.Clear();
        }

        public static WorkerPersonality PickPersonality(string npcId)
        {
            int bucket = StableHash(npcId) % 100;
            if (bucket < 50) return WorkerPersonality.Reliable;
            if (bucket < 75) return WorkerPersonality.Slacker;
            if (bucket < 90) return WorkerPersonality.Skimmer;
            return WorkerPersonality.Tough;
        }

        private static int StableHash(string value)
        {
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < value.Length; i++)
                {
                    hash ^= value[i];
                    hash *= 16777619u;
                }
                return (int)(hash & 0x7fffffff);
            }
        }
    }
}
