namespace ChessUno.Core.Chess;

public static class Reinforcements
{
    // Код виставлення збігається з game.options. Клієнт і сервер отримують варіанти з одного джерела.
    public static IEnumerable<(string Code, Position Next)> Drops(this Position p, string? effect)
    {
        int budget = effect switch { "PlusTwo" => 2, "PlusFour" => 4, _ => 0 };
        if (budget == 0 || p.InCheck(p.White)) yield break;
        foreach (var (kind, cost) in new[] { ('P', 1), ('N', 3), ('B', 3) })
        {
            if (cost > budget) continue;
            for (int i = 0; i < 32; i++)
            {
                int square = p.White ? i : 63 - i;
                if (p.Board[square] != '.' || (kind == 'P' && i < 8)) continue;
                var cells = p.Board.ToCharArray();
                cells[square] = p.White ? kind : char.ToLowerInvariant(kind);
                var next = p with { Board = new string(cells), White = !p.White, Passant = -1, Quiet = 0 };
                if (!next.InCheck(p.White)) yield return ($"{kind}@{Position.Name(square)}", next);
            }
        }
    }
}
