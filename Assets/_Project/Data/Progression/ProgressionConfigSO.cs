using UnityEngine;

namespace Cuidacoches.Data.Progression
{
    [CreateAssetMenu(menuName = "Cuidacoches/Progression/Progression Config", fileName = "ProgressionConfig")]
    public class ProgressionConfigSO : ScriptableObject
    {
        [Min(1)] public int MaxLevel = 20;
        [Min(1f)] public float BaseXp = 100f;
        [Min(1f)] public float Exponent = 1.45f;

        [Header("XP Sources")]
        [Min(0)] public int XpMillimetric = 25;
        [Min(0)] public int XpGood = 12;
        [Min(0)] public int XpPoor = 3;
        [Min(0)] public int XpCrashed = 0;
        [Min(0)] public int XpValet = 40;
        [Min(0)] public int XpWindshield = 15;
        [Min(0)] public int XpRivalKo = 35;
        [Min(0)] public int XpEscapePolice = 30;
        [Min(0)] public int XpCityEvent = 60;
        [Min(0)] public int XpCarScratch = 10;
    }
}
