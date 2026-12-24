using UnityEngine;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.Crime
{
    /// <summary>Resuelve si el jugador tiene puesta una mascara para los emisores de crimen de V1.</summary>
    public static class CrimeMaskUtility
    {
        public static bool IsPlayerMasked()
        {
            var player = GameObject.FindWithTag("Player");
            if (player == null) return false;
            var survival = player.GetComponent<SurvivalRuntime>();
            return survival != null && survival.Equipment != null && survival.Equipment.IsMasked;
        }
    }
}
