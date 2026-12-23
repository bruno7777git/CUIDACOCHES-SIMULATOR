using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.World
{
    public struct StoreRobberyResolution
    {
        public StoreRobberyAction Action;
        public int CashGained;
        public bool CommittedCrime;
        public CrimeType CrimeType;
        public bool ShopDiscountGranted;
        public float ShopDiscountMultiplier;
    }

    public static class StoreRobberyLogic
    {
        public const float HelpDiscountMultiplier = 0.8f;
        public const float HelpDiscountDurationSeconds = 120f;

        public static StoreRobberyResolution Resolve(StoreRobberyAction action, bool policeWitness, int lootCash)
        {
            switch (action)
            {
                case StoreRobberyAction.LootGrabbed:
                    return new StoreRobberyResolution
                    {
                        Action = action,
                        CashGained = Mathf.Max(0, lootCash),
                        CommittedCrime = policeWitness,
                        CrimeType = CrimeType.CivilianAssault,
                        ShopDiscountGranted = false,
                        ShopDiscountMultiplier = 1f
                    };
                case StoreRobberyAction.RobberStopped:
                    return new StoreRobberyResolution
                    {
                        Action = action,
                        CashGained = 0,
                        CommittedCrime = false,
                        ShopDiscountGranted = true,
                        ShopDiscountMultiplier = HelpDiscountMultiplier
                    };
                default:
                    return new StoreRobberyResolution
                    {
                        Action = StoreRobberyAction.Ignored,
                        CashGained = 0,
                        CommittedCrime = false,
                        ShopDiscountGranted = false,
                        ShopDiscountMultiplier = 1f
                    };
            }
        }
    }
}
