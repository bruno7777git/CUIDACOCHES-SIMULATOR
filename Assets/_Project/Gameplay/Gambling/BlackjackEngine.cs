using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Gambling
{
    public enum PlayingCardSuit
    {
        Clubs,
        Diamonds,
        Hearts,
        Spades
    }

    public enum PlayingCardRank
    {
        Ace = 1,
        Two = 2,
        Three = 3,
        Four = 4,
        Five = 5,
        Six = 6,
        Seven = 7,
        Eight = 8,
        Nine = 9,
        Ten = 10,
        Jack = 11,
        Queen = 12,
        King = 13
    }

    public readonly struct PlayingCard
    {
        public readonly PlayingCardRank Rank;
        public readonly PlayingCardSuit Suit;

        public PlayingCard(PlayingCardRank rank, PlayingCardSuit suit = PlayingCardSuit.Spades)
        {
            Rank = rank;
            Suit = suit;
        }

        public bool IsAce => Rank == PlayingCardRank.Ace;
        public int Value
        {
            get
            {
                if (Rank == PlayingCardRank.Ace) return 11;
                if (Rank == PlayingCardRank.Jack || Rank == PlayingCardRank.Queen || Rank == PlayingCardRank.King) return 10;
                return (int)Rank;
            }
        }
    }

    public enum BlackjackRoundState
    {
        Inactive,
        PlayerTurn,
        PlayerBust,
        Resolved
    }

    public enum BlackjackOutcome
    {
        PlayerWin,
        DealerWin,
        Push,
        PlayerBlackjack,
        PlayerBust
    }

    public readonly struct BlackjackRoundResult
    {
        public readonly BlackjackOutcome Outcome;
        public readonly int Bet;
        public readonly int Payout;
        public readonly int PlayerScore;
        public readonly int DealerScore;

        public BlackjackRoundResult(BlackjackOutcome outcome, int bet, int payout, int playerScore, int dealerScore)
        {
            Outcome = outcome;
            Bet = bet;
            Payout = payout;
            PlayerScore = playerScore;
            DealerScore = dealerScore;
        }
    }

    /// <summary>
    /// Motor puro de Blackjack: mazo barajado, As suave/duro, Hit/Stand/Double,
    /// croupier pide hasta 17 y pagos 1:1, 3:2 natural y Push.
    /// </summary>
    public sealed class BlackjackEngine : IGamblingGame
    {
        public const string GameIdValue = "blackjack";
        public const int MinBetValue = 10;
        public const int MaxBetValue = 500;

        private readonly List<PlayingCard> _deck = new List<PlayingCard>();
        private readonly List<PlayingCard> _playerHand = new List<PlayingCard>();
        private readonly List<PlayingCard> _dealerHand = new List<PlayingCard>();
        private readonly System.Random _rng;
        private bool _customDeck;
        private WalletSystem _wallet;
        private int _currentBet;

        public string GameId => GameIdValue;
        public bool IsRoundActive { get; private set; }
        public int MinBet => MinBetValue;
        public int MaxBet => MaxBetValue;
        public int CurrentBet => _currentBet;
        public IReadOnlyList<PlayingCard> PlayerHand => _playerHand;
        public IReadOnlyList<PlayingCard> DealerHand => _dealerHand;
        public int PlayerScore => EvaluateHandValue(_playerHand);
        public int DealerScore => EvaluateHandValue(_dealerHand);
        public BlackjackRoundResult LastResult { get; private set; }
        public bool IsNaturalBlackjack => _playerHand.Count == 2 && PlayerScore == 21;

        public BlackjackEngine(int seed = 0)
        {
            _rng = seed != 0 ? new System.Random(seed) : new System.Random();
        }

        /// <summary>Inyecta un mazo en orden de reparto (primer elemento se reparte primero).</summary>
        public void LoadDeckForTesting(IEnumerable<PlayingCard> cardsInDrawOrder)
        {
            _deck.Clear();
            if (cardsInDrawOrder != null) _deck.AddRange(cardsInDrawOrder);
            _customDeck = true;
        }

        public static int EvaluateHandValue(IReadOnlyList<PlayingCard> cards)
        {
            if (cards == null) return 0;
            int total = 0;
            int aces = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].IsAce)
                {
                    aces++;
                    total += 11;
                }
                else
                {
                    total += cards[i].Value;
                }
            }
            while (total > 21 && aces > 0)
            {
                total -= 10;
                aces--;
            }
            return total;
        }

        public bool StartRound(int bet, WalletSystem wallet)
        {
            if (IsRoundActive || wallet == null) return false;
            if (bet < MinBetValue || bet > MaxBetValue) return false;
            if (!wallet.TrySpend(bet, TransactionSource.Gambling)) return false;

            _wallet = wallet;
            _currentBet = bet;
            LastResult = default;
            _playerHand.Clear();
            _dealerHand.Clear();
            EnsureDeck();
            _playerHand.Add(DrawCard());
            _dealerHand.Add(DrawCard());
            _playerHand.Add(DrawCard());
            _dealerHand.Add(DrawCard());
            IsRoundActive = true;
            return true;
        }

        public BlackjackRoundState Hit()
        {
            if (!IsRoundActive) return BlackjackRoundState.Inactive;
            if (IsNaturalBlackjack) return BlackjackRoundState.PlayerTurn;
            _playerHand.Add(DrawCard());
            if (PlayerScore > 21)
            {
                Finish(BlackjackOutcome.PlayerBust, _currentBet, 0f, _wallet);
                return BlackjackRoundState.PlayerBust;
            }
            return BlackjackRoundState.PlayerTurn;
        }

        public BlackjackRoundResult Stand(WalletSystem wallet)
        {
            if (!IsRoundActive) return LastResult;
            var activeWallet = _wallet ?? wallet;
            bool playerNatural = IsNaturalBlackjack;
            bool dealerNatural = _dealerHand.Count == 2 && DealerScore == 21;

            if (playerNatural && dealerNatural)
            {
                return Finish(BlackjackOutcome.Push, _currentBet, 1f, activeWallet);
            }
            if (playerNatural)
            {
                return Finish(BlackjackOutcome.PlayerBlackjack, _currentBet, 2.5f, activeWallet);
            }
            if (dealerNatural)
            {
                return Finish(BlackjackOutcome.DealerWin, _currentBet, 0f, activeWallet);
            }

            while (DealerScore < 17 && _dealerHand.Count < 12)
            {
                _dealerHand.Add(DrawCard());
            }

            int playerScore = PlayerScore;
            int dealerScore = DealerScore;
            if (dealerScore > 21 || playerScore > dealerScore)
            {
                return Finish(BlackjackOutcome.PlayerWin, _currentBet, 2f, activeWallet);
            }
            if (playerScore == dealerScore)
            {
                return Finish(BlackjackOutcome.Push, _currentBet, 1f, activeWallet);
            }
            return Finish(BlackjackOutcome.DealerWin, _currentBet, 0f, activeWallet);
        }

        public bool TryDouble(WalletSystem wallet)
        {
            if (!IsRoundActive || _playerHand.Count != 2 || IsNaturalBlackjack) return false;
            var activeWallet = _wallet ?? wallet;
            if (activeWallet == null) return false;
            int extraBet = _currentBet;
            if (activeWallet.Balance < extraBet) return false;
            if (!activeWallet.TrySpend(extraBet, TransactionSource.Gambling)) return false;

            _currentBet += extraBet;
            _playerHand.Add(DrawCard());
            if (PlayerScore > 21)
            {
                Finish(BlackjackOutcome.PlayerBust, _currentBet, 0f, activeWallet);
            }
            else
            {
                Stand(activeWallet);
            }
            return true;
        }

        public void CancelOrAbandonRound()
        {
            if (!IsRoundActive) return;
            int bet = _currentBet;
            if (_wallet != null && bet > 0)
            {
                _wallet.AddMoney(bet, TransactionSource.Gambling);
            }
            LastResult = new BlackjackRoundResult(BlackjackOutcome.Push, bet, bet, PlayerScore, DealerScore);
            IsRoundActive = false;
            _currentBet = 0;
            _customDeck = false;
            EventBus.Publish(new GamblingRoundResolvedEvent(GameIdValue, bet, bet));
        }

        private BlackjackRoundResult Finish(BlackjackOutcome outcome, int bet, float multiplier, WalletSystem wallet)
        {
            int payout;
            if (multiplier <= 0f) payout = 0;
            else if (Mathf.Approximately(multiplier, 2.5f)) payout = Mathf.RoundToInt(bet * 2.5f);
            else payout = Mathf.RoundToInt(bet * multiplier);

            if (wallet != null && payout > 0)
            {
                wallet.AddMoney(payout, TransactionSource.Gambling);
            }
            var result = new BlackjackRoundResult(outcome, bet, payout, PlayerScore, DealerScore);
            LastResult = result;
            IsRoundActive = false;
            _currentBet = 0;
            _customDeck = false;
            EventBus.Publish(new GamblingRoundResolvedEvent(GameIdValue, bet, payout));
            return result;
        }

        private PlayingCard DrawCard()
        {
            if (_deck.Count == 0) EnsureDeck();
            var card = _deck[0];
            _deck.RemoveAt(0);
            return card;
        }

        private void EnsureDeck()
        {
            if (_customDeck && _deck.Count > 0) return;
            if (_deck.Count >= 15) return;
            _customDeck = false;
            _deck.Clear();
            var suits = new[]
            {
                PlayingCardSuit.Clubs, PlayingCardSuit.Diamonds, PlayingCardSuit.Hearts, PlayingCardSuit.Spades
            };
            for (int s = 0; s < suits.Length; s++)
            {
                for (int r = 1; r <= 13; r++)
                {
                    _deck.Add(new PlayingCard((PlayingCardRank)r, suits[s]));
                }
            }
            for (int i = _deck.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                var tmp = _deck[i];
                _deck[i] = _deck[j];
                _deck[j] = tmp;
            }
        }
    }
}
