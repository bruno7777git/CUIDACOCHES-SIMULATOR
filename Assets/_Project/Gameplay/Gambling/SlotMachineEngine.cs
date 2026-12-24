using System;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Gambling;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Gambling
{
    public enum SlotSymbol
    {
        Limon = 0,
        Birra = 1,
        Pucho = 2,
        Auto = 3,
        LlaveValet = 4,
        Billete = 5,
        SevenCroto = 6
    }

    public readonly struct SlotSpinResult
    {
        public readonly bool Success;
        public readonly SlotSymbol[] Symbols;
        public readonly int Bet;
        public readonly int Payout;
        public readonly float Multiplier;
        public readonly bool IsJackpot;

        public SlotSpinResult(bool success, SlotSymbol[] symbols, int bet, int payout, float multiplier, bool isJackpot)
        {
            Success = success;
            Symbols = symbols ?? new SlotSymbol[0];
            Bet = bet;
            Payout = payout;
            Multiplier = multiplier;
            IsJackpot = isJackpot;
        }

        public static SlotSpinResult Failed(int bet)
        {
            return new SlotSpinResult(false, new SlotSymbol[0], bet, 0, 0f, false);
        }
    }

    /// <summary>
    /// Motor puro de Tragaperras de 3 rodillos con tabla de premios configurable:
    /// 2 iguales 1x-1.5x, 3 comunes 4x-8x, 3 Billete 15x y 3 SevenCroto (Jackpot) 40x.
    /// </summary>
    public sealed class SlotMachineEngine : IGamblingGame
    {
        private static readonly int[] DefaultWeights = { 28, 24, 20, 12, 8, 5, 3 };
        private static readonly float[] DefaultTwoMatch = { 1f, 1f, 1f, 1.25f, 1.5f, 1.5f, 1.5f };
        private static readonly float[] DefaultThreeMatch = { 4f, 4f, 5f, 6f, 8f, 15f, 40f };
        private const int SymbolCount = 7;

        private readonly SlotMachineConfigSO _config;
        private readonly System.Random _rng;

        public string GameId => _config != null && !string.IsNullOrEmpty(_config.GameId) ? _config.GameId : "slots";
        public bool IsRoundActive => false;
        public int MinBet => _config != null ? Mathf.Max(1, _config.MinBet) : 5;
        public int MaxBet => _config != null ? Mathf.Max(MinBet, _config.MaxBet) : 50;

        public SlotMachineEngine(SlotMachineConfigSO config = null, int seed = 0)
        {
            _config = config;
            _rng = seed != 0 ? new System.Random(seed) : new System.Random();
        }

        public void CancelOrAbandonRound()
        {
            // La tirada es instantanea: no hay ronda abierta que cancelar.
        }

        public float EvaluatePayoutMultiplier(SlotSymbol r1, SlotSymbol r2, SlotSymbol r3)
        {
            if (r1 == r2 && r2 == r3)
            {
                return GetThreeMatch(r1);
            }
            if (r1 == r2 || r1 == r3 || r2 == r3)
            {
                SlotSymbol pair = r1 == r2 ? r1 : (r1 == r3 ? r1 : r2);
                return GetTwoMatch(pair);
            }
            return 0f;
        }

        public SlotSpinResult TrySpin(int bet, WalletSystem wallet, Func<int, int> rng = null)
        {
            if (wallet == null || bet < MinBet || bet > MaxBet) return SlotSpinResult.Failed(bet);
            if (wallet.Balance < bet) return SlotSpinResult.Failed(bet);
            if (!wallet.TrySpend(bet, TransactionSource.Gambling)) return SlotSpinResult.Failed(bet);

            var symbols = new[]
            {
                DrawSymbol(rng),
                DrawSymbol(rng),
                DrawSymbol(rng)
            };
            float multiplier = EvaluatePayoutMultiplier(symbols[0], symbols[1], symbols[2]);
            int payout = multiplier > 0f ? Mathf.RoundToInt(bet * multiplier) : 0;
            if (payout > 0) wallet.AddMoney(payout, TransactionSource.Gambling);

            bool jackpot = symbols[0] == SlotSymbol.SevenCroto &&
                           symbols[1] == SlotSymbol.SevenCroto &&
                           symbols[2] == SlotSymbol.SevenCroto;
            EventBus.Publish(new GamblingRoundResolvedEvent(GameId, bet, payout));
            return new SlotSpinResult(true, symbols, bet, payout, multiplier, jackpot);
        }

        private SlotSymbol DrawSymbol(Func<int, int> rng)
        {
            int[] weights = _config != null && _config.SymbolWeights != null && _config.SymbolWeights.Length >= SymbolCount
                ? _config.SymbolWeights
                : DefaultWeights;
            int total = 0;
            for (int i = 0; i < SymbolCount; i++) total += Mathf.Max(0, weights[i]);
            if (total <= 0)
            {
                int uniform = rng != null ? rng(SymbolCount) : _rng.Next(SymbolCount);
                return (SlotSymbol)Mathf.Clamp(Mathf.Abs(uniform) % SymbolCount, 0, SymbolCount - 1);
            }
            int roll = rng != null ? rng(total) : _rng.Next(total);
            roll = Mathf.Abs(roll) % total;
            int acc = 0;
            for (int i = 0; i < SymbolCount; i++)
            {
                acc += Mathf.Max(0, weights[i]);
                if (roll < acc) return (SlotSymbol)i;
            }
            return SlotSymbol.SevenCroto;
        }

        private float GetTwoMatch(SlotSymbol symbol)
        {
            float[] table = _config != null && _config.TwoMatchPayouts != null && _config.TwoMatchPayouts.Length >= SymbolCount
                ? _config.TwoMatchPayouts
                : DefaultTwoMatch;
            return table[Mathf.Clamp((int)symbol, 0, SymbolCount - 1)];
        }

        private float GetThreeMatch(SlotSymbol symbol)
        {
            float[] table = _config != null && _config.ThreeMatchPayouts != null && _config.ThreeMatchPayouts.Length >= SymbolCount
                ? _config.ThreeMatchPayouts
                : DefaultThreeMatch;
            return table[Mathf.Clamp((int)symbol, 0, SymbolCount - 1)];
        }
    }
}
