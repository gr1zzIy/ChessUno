namespace ChessUno.Core.Chess;

public readonly record struct Move(int From, int To, char Promotion = '\0')
{
    public string Code => Position.Name(From) + Position.Name(To)
        + (Promotion == '\0' ? "" : Promotion.ToString());
}

// a1 = 0, h8 = 63. Великі літери позначають білих.
public sealed record Position(
    string Board = "RNBQKBNRPPPPPPPP................................pppppppprnbqkbnr",
    bool White = true, string Rights = "KQkq", int Passant = -1, int Quiet = 0)
{
    public static string Name(int square) => $"{(char)('a' + square % 8)}{1 + square / 8}";
    public bool IsCapture(Move move) => Board[move.To] != '.' ||
        (move.To == Passant && char.ToUpperInvariant(Board[move.From]) == 'P');

    /// <summary>Будує наступну позицію без зміни вихідної. Легальність перевіряє MoveGenerator.</summary>
    public Position Apply(Move move)
    {
        var (from, to, promotion) = move;
        var cells = Board.ToCharArray();
        var piece = char.ToUpperInvariant(cells[from]);
        var rights = Rights;
        if (piece == 'K')
        {
            rights = White ? rights.Replace("K", "").Replace("Q", "")
                           : rights.Replace("k", "").Replace("q", "");
            if (Math.Abs(to - from) == 2)
            {
                int corner = to > from ? from + 3 : from - 4;
                cells[(to + from) / 2] = cells[corner];
                cells[corner] = '.';
            }
        }
        foreach (var (corner, flag) in new[] { (0, "Q"), (7, "K"), (56, "q"), (63, "k") })
            if (corner == from || corner == to) rights = rights.Replace(flag, "");

        if (piece == 'P' && to == Passant) cells[to + (White ? -8 : 8)] = '.';
        cells[to] = promotion == '\0' ? cells[from] : White ? char.ToUpperInvariant(promotion) : promotion;
        cells[from] = '.';
        int target = piece == 'P' && Math.Abs(to - from) == 16 ? (to + from) / 2 : -1;
        return new(new string(cells), !White, rights, target, piece == 'P' || IsCapture(move) ? 0 : Quiet + 1);
    }

    public bool Insufficient()
    {
        var material = Enumerable.Range(0, 64).Where(i => !".Kk".Contains(Board[i])).ToArray();
        return material.Length == 0 ||
            material.Length == 1 && "Nn".Contains(Board[material[0]]) ||
            material.All(i => "Bb".Contains(Board[i])) &&
            material.Select(i => (i % 8 + i / 8) % 2).Distinct().Count() == 1;
    }
}
