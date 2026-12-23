using UnityEngine;
using UnityEngine.Localization;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Data.AI
{
    [CreateAssetMenu(menuName = "Cuidacoches/AI/NpcArchetype", fileName = "Npc_")]
    public class NpcArchetypeSO : ScriptableObject
    {
        public string Id;
        public LocalizedString DisplayName;
        public NpcRole Role = NpcRole.Pedestrian;
        [Range(-100, 100)] public int InitialRelationshipScore = 0;
        [Min(1f)] public float MaxHealth = 60f;
        [Min(0.5f)] public float MoveSpeed = 3.2f;
        [Min(1f)] public float VisionRange = 14f;
        [Range(10f, 180f)] public float VisionAngle = 110f;
        [Min(1f)] public float HearingRadius = 8f;
        [Min(0f)] public float MeleeDamage = 8f;
        public string[] BarkTableKeys;
        public GameObject Prefab;
    }
}
