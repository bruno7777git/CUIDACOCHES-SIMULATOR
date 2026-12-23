using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.AI
{
    public sealed class CuidacochesBrainState
    {
        public string NpcId { get; }
        public int RelationshipScore { get; private set; }
        public bool IsInCombat { get; private set; }

        public CuidacochesRelationTier RelationTier
        {
            get
            {
                if (RelationshipScore < 0) return CuidacochesRelationTier.Rival;
                if (RelationshipScore >= 25) return CuidacochesRelationTier.Friend;
                return CuidacochesRelationTier.Neutral;
            }
        }

        public CuidacochesBrainState(string npcId, int initialScore)
        {
            NpcId = string.IsNullOrEmpty(npcId) ? "cuidacoches_npc" : npcId;
            RelationshipScore = Mathf.Clamp(initialScore, -100, 100);
        }

        public void SetRelationshipScoreRaw(int score)
        {
            RelationshipScore = Mathf.Clamp(score, -100, 100);
        }

        public void ChangeRelationship(int delta)
        {
            RelationshipScore = Mathf.Clamp(RelationshipScore + delta, -100, 100);
        }

        public bool ShouldAssistPlayerInFight()
        {
            return RelationshipScore >= 70;
        }

        public void SetInCombat(bool inCombat)
        {
            IsInCombat = inCombat;
        }

        public bool TryShareVice(int scoreGain = 20)
        {
            if (IsInCombat) return false;
            ChangeRelationship(Mathf.Abs(scoreGain));
            EventBus.Publish(new SocialShareEvent(NpcId, RelationshipScore, RelationTier));
            return true;
        }

        public void OnPlayerAttacked()
        {
            IsInCombat = true;
            if (RelationshipScore >= 0)
            {
                RelationshipScore = -35;
            }
            else
            {
                ChangeRelationship(-25);
            }
        }

        public bool TryTransferZoneOwnership(StreetZone zone, string newOwnerId)
        {
            if (zone == null || string.IsNullOrEmpty(newOwnerId) || zone.OwnerId == newOwnerId) return false;
            string previous = zone.OwnerId;
            zone.SetOwner(newOwnerId);
            EventBus.Publish(new StreetZoneOwnerChangedEvent(zone.ZoneId, previous, newOwnerId));
            return true;
        }

        public int ExecuteTentRaid(TentStash stash, Vector3 tentPosition, bool isPlayerProtecting, int maxSteal = 25)
        {
            if (RelationTier != CuidacochesRelationTier.Rival || stash == null || isPlayerProtecting)
            {
                return 0;
            }

            int stolen = stash.StealCashUpTo(maxSteal);
            EventBus.Publish(new TentThreatenedEvent(tentPosition, NpcId, stolen));
            return stolen;
        }
    }
}
