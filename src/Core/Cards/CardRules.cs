using RookFlux.Core.Chess;

namespace RookFlux.Core.Cards;

public static class CardRules
{
    public static bool CanPlay(Card card, Card top, Position p, Move move)
    {
        if (card.Effect == "Prism") return true;
        if (card.Color != top.Color && (card.Lane == 0 || card.Lane != top.Lane)) return false;
        if (card.Effect == "Silence") return true;

        int file = move.To % 8;
        return card.Effect == "Ward" && Math.Min(file + 1, 8 - file) == card.Lane
            && "PpNnBb".Contains(p.Board[move.From]) && move.Promotion == '\0'
            && !p.IsCapture(move) && !p.Apply(move).InCheck(!p.White);
    }

    public static List<Move> Replies(Position p, int? ward)
    {
        var moves = p.Legal();
        if (ward == null || p.InCheck(p.White)) return moves;

        // При взятті на проході пішак стоїть поза клітинкою призначення.
        var allowed = moves.Where(m => m.To != ward &&
            !(m.To == p.Passant && "Pp".Contains(p.Board[m.From]) && m.To + (p.White ? -8 : 8) == ward)).ToList();
        return allowed.Count == 0 ? moves : allowed;
    }
}
