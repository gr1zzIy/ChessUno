namespace ChessUno.Core.Chess;

public static class MoveGenerator
{
    private static readonly (int X, int Y)[] Straight = [(1,0),(-1,0),(0,1),(0,-1)];
    private static readonly (int X, int Y)[] Diagonal = [(1,1),(-1,1),(1,-1),(-1,-1)];
    private static readonly (int X, int Y)[] All = [..Straight, ..Diagonal];
    private static readonly (int X, int Y)[] Knights =
        [(1,2),(2,1),(-1,2),(-2,1),(1,-2),(2,-1),(-1,-2),(-2,-1)];

    public static bool InCheck(this Position p, bool white) =>
        Attacked(p, p.Board.IndexOf(white ? 'K' : 'k'), !white);

    private static bool Attacked(Position p, int target, bool white) =>
        Pieces(p, white).Any(i => Targets(p, i, true).Contains(target));

    private static IEnumerable<int> Pieces(Position p, bool white) =>
        Enumerable.Range(0, 64).Where(i => p.Board[i] != '.' && char.IsUpper(p.Board[i]) == white);

    /// <summary>Відкидає ходи, після яких власний король залишається під ударом.</summary>
    public static List<Move> Legal(this Position p)
    {
        List<Move> moves = [];
        foreach (int from in Pieces(p, p.White))
        {
            char kind = char.ToUpperInvariant(p.Board[from]);
            var targets = Targets(p, from, false);
            if (kind == 'K') targets = targets.Concat(Castles(p, from));
            foreach (int to in targets)
            {
                if (p.Board[to] != '.' && char.IsUpper(p.Board[to]) == p.White) continue;
                if (p.Apply(new(from, to)).InCheck(p.White)) continue;
                if (kind == 'P' && to / 8 is 0 or 7)
                {
                    foreach (char choice in "qrbn") moves.Add(new(from, to, choice));
                }
                else moves.Add(new(from, to));
            }
        }
        return moves;
    }

    private static IEnumerable<int> Targets(Position p, int from, bool attacks)
    {
        char piece = char.ToUpperInvariant(p.Board[from]);
        int x = from % 8, y = from / 8;
        if (piece == 'P')
        {
            int step = char.IsUpper(p.Board[from]) ? 8 : -8;
            int next = from + step;
            foreach (int offset in new[] { -1, 1 })
                if (x + offset is >= 0 and < 8 &&
                    (attacks || p.Board[next + offset] != '.' || next + offset == p.Passant))
                    yield return next + offset;
            if (attacks || p.Board[next] != '.') yield break;
            yield return next;
            if (y == (step > 0 ? 1 : 6) && p.Board[next + step] == '.') yield return next + step;
            yield break;
        }

        var directions = piece switch { 'R' => Straight, 'B' => Diagonal, 'N' => Knights, _ => All };
        foreach (var (dx, dy) in directions)
        {
            int file = x + dx, rank = y + dy;
            while (file is >= 0 and < 8 && rank is >= 0 and < 8)
            {
                int to = rank * 8 + file;
                yield return to;
                if (piece is 'K' or 'N' || p.Board[to] != '.') break;
                file += dx;
                rank += dy;
            }
        }
    }

    private static IEnumerable<int> Castles(Position p, int from)
    {
        if (from != (p.White ? 4 : 60) || p.InCheck(p.White)) yield break;
        foreach (int step in new[] { -1, 1 })
        {
            char flag = step == 1 ? 'K' : 'Q';
            if (!p.Rights.Contains(p.White ? flag : char.ToLowerInvariant(flag))) continue;
            if (p.Board[from + step] != '.' || p.Board[from + 2 * step] != '.') continue;
            if (step == -1 && p.Board[from - 3] != '.') continue;
            if (!p.Apply(new(from, from + step)).InCheck(p.White)) yield return from + 2 * step;
        }
    }
}
