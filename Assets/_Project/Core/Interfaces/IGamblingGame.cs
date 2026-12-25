namespace Cuidacoches.Core.Interfaces
{
    /// <summary>Contrato comun para los juegos de apuestas del garito (Blackjack, Tragaperras y futuros).</summary>
    public interface IGamblingGame
    {
        string GameId { get; }
        bool IsRoundActive { get; }
        int MinBet { get; }
        int MaxBet { get; }
        void CancelOrAbandonRound();
    }
}
