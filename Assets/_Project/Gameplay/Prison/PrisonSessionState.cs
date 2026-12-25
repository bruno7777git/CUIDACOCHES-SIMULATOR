using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Prison
{
    /// <summary>
    /// Estado puro de una sesion carcelaria rapida: fianza acotada, condena de 30 a 90 s,
    /// actividades que descuentan tiempo/XP y recargo acotado si el guardia atrapa una fuga.
    /// </summary>
    public sealed class PrisonSessionState
    {
        public const float MinSentenceSeconds = 30f;
        public const float MaxSentenceSeconds = 90f;
        public const int MinBailCost = 80;
        public const int MaxBailCost = 350;
        public const float EscapeCatchAddedSeconds = 15f;
        public const int EscapeCatchAddedBail = 40;

        private readonly System.Collections.Generic.HashSet<string> _completedActivities = new System.Collections.Generic.HashSet<string>();

        public ArrestContext Context { get; }
        public int ConfiscatedCount { get; }
        public int BailCost { get; private set; }
        public float RemainingSentenceSeconds { get; private set; }
        public bool HasEscapeTool { get; private set; }
        public int EscapeFailures { get; private set; }
        public int TotalXpAwarded { get; private set; }
        public bool SleptOnBunk { get; private set; }
        public bool IsSentenceServed => RemainingSentenceSeconds <= 0f;

        public PrisonSessionState(ArrestContext context, int confiscatedCount)
        {
            Context = context;
            ConfiscatedCount = Mathf.Max(0, confiscatedCount);

            int bail = Mathf.Max(MinBailCost, context.BaseFine * 2);
            if (context.WasPoliceAssault) bail += 100;
            BailCost = Mathf.Clamp(bail, MinBailCost, MaxBailCost);

            float sentence = 30f + Mathf.Clamp(context.BaseFine, 0, 100) * 0.5f;
            if (context.WasPoliceAssault) sentence += 15f;
            RemainingSentenceSeconds = Mathf.Clamp(sentence, MinSentenceSeconds, MaxSentenceSeconds);
        }

        public void GrantEscapeTool()
        {
            HasEscapeTool = true;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || IsSentenceServed) return;
            RemainingSentenceSeconds = Mathf.Max(0f, RemainingSentenceSeconds - deltaTime);
        }

        public bool HasCompletedActivity(string activityId)
        {
            return !string.IsNullOrEmpty(activityId) && _completedActivities.Contains(activityId);
        }

        public bool TryPerformActivity(string activityId, float reductionSeconds, int xpReward, out int remainingSeconds)
        {
            remainingSeconds = Mathf.RoundToInt(RemainingSentenceSeconds);
            if (IsSentenceServed) return false;
            if (!string.IsNullOrEmpty(activityId) && !_completedActivities.Add(activityId)) return false;
            remainingSeconds = PerformActivity(reductionSeconds, xpReward);
            return true;
        }

        /// <summary>Descuenta condena y acumula XP; devuelve los segundos restantes redondeados.</summary>
        public int PerformActivity(float reductionSeconds, int xpReward)
        {
            if (reductionSeconds > 0f)
            {
                RemainingSentenceSeconds = Mathf.Max(0f, RemainingSentenceSeconds - reductionSeconds);
            }
            if (xpReward > 0) TotalXpAwarded += xpReward;
            return Mathf.RoundToInt(RemainingSentenceSeconds);
        }

        /// <summary>Acelera la condena a cero al instante para salir gratis de la carcel.</summary>
        public bool SleepOnBunk()
        {
            if (IsSentenceServed) return false;
            SleptOnBunk = true;
            RemainingSentenceSeconds = 0f;
            return true;
        }

        /// <summary>Recargo acotado por fuga fallida: respeta el techo de 90 s y $350.</summary>
        public void OnEscapeCaught()
        {
            EscapeFailures++;
            RemainingSentenceSeconds = Mathf.Min(MaxSentenceSeconds, RemainingSentenceSeconds + EscapeCatchAddedSeconds);
            BailCost = Mathf.Min(MaxBailCost, BailCost + EscapeCatchAddedBail);
        }

        public static int ConfiscateContraband(InventoryBag bag)
        {
            return bag != null ? bag.RemoveAllIllegalItems() : 0;
        }
    }
}
