using ChessUno.Core.Cards;
using ChessUno.Core.Chess;

namespace ChessUno.Core;

public sealed class RuleViolation(string message) : Exception(message);
public sealed record Turn(bool White, string Move, Card? Card, bool Check, int Series, string Effect, string Board, bool Swapped);

public sealed class Match
{
    public int RulesVersion { get; set; }
    public long[] Banks { get; set; } = [];
    [System.Text.Json.Serialization.JsonIgnore]
    public Card? ActiveCard => Position.InCheck(Position.White) ? null : Deck.Pile[^1];
    public Position Position { get; set; } = new();
    public Deck Deck { get; set; } = new();
    public bool Swapped { get; set; }
    public int Series { get; set; }
    public int Remaining { get; set; }
    public int Total { get; set; }
    public string? Choice { get; set; }
    public string? Result { get; set; }
    public List<Turn> History { get; set; } = [];
    public Dictionary<string, int> Visits { get; set; } = [];

    public static Match Start(Deck? deck = null)
    {
        var game = new Match { RulesVersion = 3, Deck = deck ?? Deck.Deal() };
        game.RecordPosition(game.Position.Legal());
        game.BeginSeries();
        return game;
    }

    public bool IsWhite(int seat, int round) => (seat == round % 2) != Swapped;

    private void BeginSeries()
    {
        Choice = null;
        do
        {
            Series++;
            if (Position.InCheck(Position.White))
            {
                Total = Remaining = 1;
                return;
            }
            var card = Deck.Reveal();
            Total = Remaining = CardRules.Moves(card);
            if (card.Effect == "Reverse") Reverse();
            if (Remaining > 0) return;
            History.Add(new(Position.White, "", card, false, Series, "Pass", Position.Board, Swapped));
            Position = Position with { White = !Position.White, Passant = -1 };
            Evaluate(Position.Legal());
        } while (Result == null);
    }

    private void Reverse()
    {
        // Гравець зберігає чергу, але тепер керує іншим кольором.
        Swapped = !Swapped;
        Position = Position with { White = !Position.White, Passant = -1 };
        if (Position.Legal().Count == 0)
        {
            Result = "draw:stalemate";
            Remaining = 0;
        }
    }

    public void Choose(bool white, string? choice)
    {
        EnsureTurn(white);
        if (ActiveCard is not { Effect: "Wild" } card || Choice != null)
            throw new RuleViolation("Зараз не можна обрати дію.");
        Choice = CardRules.Resolve(card, choice);
        if (Choice == "Reverse") Reverse();
    }

    public string[] Options(bool white)
    {
        if (Result != null || white != Position.White) return [];
        var effect = Choice ?? ActiveCard?.Effect;
        if (effect == "Wild") return [];
        return Position.Legal().Select(m => m.Code)
            .Concat(Position.Drops(effect).Select(d => d.Code)).ToArray();
    }

    private void EnsureTurn(bool white)
    {
        EnsureActive();
        if (white != Position.White) throw new RuleViolation("Зараз хід суперника.");
    }

    /// <summary>Застосовує одну легальну дію, перевіряє завершення партії та передає чергу.</summary>
    /// <remarks>Хід у межах серії не відкриває наступну карту. Шах завжди перериває серію.</remarks>
    public void Play(bool white, string code)
    {
        EnsureTurn(white);
        var card = ActiveCard;
        string effect = Choice ?? card?.Effect ?? "Defense";
        if (effect == "Wild") throw new RuleViolation("Спочатку обери дію джокера.");
        if (code.Length == 4 && code[1] == '@')
        {
            Position = Position.Drops(effect).SingleOrDefault(d => d.Code == code).Next
                ?? throw new RuleViolation("Цю фігуру тут виставити не можна.");
        }
        else
        {
            var move = Position.Legal().SingleOrDefault(m => m.Code == code);
            if (move == default) throw new RuleViolation("Цей хід недоступний.");
            Position = Position.Apply(move);
        }
        bool check = Position.InCheck(!white);
        History.Add(new(white, code, card, check, Series, effect, Position.Board, Swapped));
        Remaining--;
        // Мат і пат мають пріоритет над продовженням серії.
        var replies = Position.Legal();
        if (replies.Count == 0)
        {
            Result = check ? Win(white, "mate") : "draw:stalemate";
            Remaining = 0;
            return;
        }
        if (check) Remaining = 0;
        if (Remaining > 0 || (!check && effect == "Skip"))
            Position = Position with { White = white, Passant = -1 };

        Evaluate(Position.White == white ? Position.Legal() : replies);
        if (Result != null) Remaining = 0;
        else if (Remaining == 0) BeginSeries();
    }

    private void Evaluate(List<Move> replies)
    {
        int visits = RecordPosition(replies);
        if (replies.Count == 0) Result = "draw:stalemate";
        else if (Position.Insufficient()) Result = "draw:material";
        else if (Position.Quiet >= 100) Result = "draw:fifty";
        else if (visits >= 3) Result = "draw:repeat";
    }

    // Повтор визначаємо за шаховою позицією та розподілом кольорів.
    // Ціль взяття на проході важлива лише за наявності легального взяття.
    private int RecordPosition(List<Move> replies)
    {
        int ep = replies.Any(m => m.To == Position.Passant && "Pp".Contains(Position.Board[m.From])) ? Position.Passant : -1;
        string key = $"{Position.Board}/{Position.White}/{Position.Rights}/{ep}/{Swapped}";
        return Visits[key] = Visits.GetValueOrDefault(key) + 1;
    }

    public void Resign(bool white)
    {
        EnsureActive();
        Result = Win(!white, "resign");
    }

    private static string Win(bool white, string reason) => (white ? "white:" : "black:") + reason;

    private void EnsureActive()
    {
        if (Result != null) throw new RuleViolation("Партію вже завершено.");
    }
}
