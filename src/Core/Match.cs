using RookFlux.Core.Cards;
using RookFlux.Core.Chess;

namespace RookFlux.Core;

public sealed class RuleViolation(string message) : Exception(message);
public sealed record Turn(bool White, string Move, Card Card, bool Check, int Series, string Effect);

public sealed class Match
{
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
        var game = new Match { Deck = deck ?? Deck.Deal() };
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
            var card = Deck.Reveal();
            Total = Remaining = CardRules.Moves(card);
            if (Remaining > 0) return;
            // Нуль під шахом не може відібрати право на захист.
            if (Position.InCheck(Position.White))
            {
                Total = Remaining = 1;
                return;
            }
            History.Add(new(Position.White, "", card, false, Series, "Pass"));
            Position = Position with { White = !Position.White, Passant = -1 };
            Evaluate(Position.Legal());
        } while (Result == null);
    }

    public string[] Options(bool white) => Result == null && white == Position.White
        ? Position.Legal().Select(m => m.Code).ToArray() : [];

    public void Play(bool white, string code, string? choice = null)
    {
        EnsureActive();
        if (white != Position.White) throw new RuleViolation("Зараз хід суперника.");
        var move = Position.Legal().SingleOrDefault(m => m.Code == code);
        if (move == default) throw new RuleViolation("Цей хід недоступний.");
        var card = Deck.Pile[^1];
        if (Choice != null && choice != null) throw new RuleViolation("Дію вже обрано.");
        string effect = CardRules.Resolve(card, Choice ?? choice);
        if (choice != null)
        {
            Choice = choice;
            Total = Remaining = CardRules.Moves(card with { Effect = effect });
        }

        Position = Position.Apply(move);
        bool check = Position.InCheck(!white);
        History.Add(new(white, code, card, check, Series, effect));
        Remaining--;
        // Мат і пат перевіряємо до додаткового ходу чи обміну сторонами.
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
        else if (!check && effect == "Reverse")
            Swapped = !Swapped;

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
