using UnityEngine;

namespace Cuidacoches.Data.Gambling
{
    /// <summary>
    /// Configuracion de una maquina Tragaperras: pesos por simbolo (indice alineado con
    /// SlotSymbol: Limon, Birra, Pucho, Auto, LlaveValet, Billete, SevenCroto) y tabla de premios.
    /// </summary>
    [CreateAssetMenu(menuName = "Cuidacoches/Gambling/Slot Machine Config", fileName = "SlotConfig_")]
    public class SlotMachineConfigSO : ScriptableObject
    {
        public string GameId = "slots";
        [Min(1)] public int MinBet = 5;
        [Min(1)] public int MaxBet = 50;
        public int[] SymbolWeights = { 28, 24, 20, 12, 8, 5, 3 };
        public float[] TwoMatchPayouts = { 1f, 1f, 1f, 1.25f, 1.5f, 1.5f, 1.5f };
        public float[] ThreeMatchPayouts = { 4f, 4f, 5f, 6f, 8f, 15f, 40f };
    }
}
