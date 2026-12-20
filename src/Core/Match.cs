using RookFlux.Core.Cards;
using RookFlux.Core.Chess;

namespace RookFlux.Core;

public sealed class RuleViolation(string message) : Exception(message);
public sealed record Turn(bool White, string Move, Card? Card, bool Check);
public sealed record Option(string Move, int[] Cards);

public sealed class Match
{
    public Position Position { get; set; } = new();
    public Deck Deck { get; set; } = new();
    public int? Ward { get; set; }
    public bool Silenced { get; set; }
    public string? Result { get; set; }
    public List<Turn> History { get; set; } = [];
    public Dictionary<string, int> Visits { get; set; } = [];

    public static Match Start()
    {
        var game = new Match { Deck = Deck.Deal() };
        game.RecordPosition(game.Position.Legal());
        return game;
    }

    private bool Accepts(Card card, Move move) =>
        !Silenced && CardRules.CanPlay(card, Deck.Pile[^1], Position, move);

    public Option[] Options(bool white)
    {
        if (Result != null || white != Position.White) return [];
        return CardRules.Replies(Position, Ward).Select(move =>
            new Option(move.Code, Deck.Hand(white).Where(c => Accepts(c, move))
                .Select(c => c.Id).ToArray())).ToArray();
    }

    public void Play(bool white, string code, int? cardId)
    {
        EnsureActive();
        if (white != Position.White) throw new RuleViolation("Зараз хід суперника.");
        var move = CardRules.Replies(Position, Ward).SingleOrDefault(m => m.Code == code);
        if (move == default) throw new RuleViolation("Цей хід недоступний.");

        Card? card = null;
        if (cardId.HasValue)
        {
            card = Deck.Hand(white).SingleOrDefault(c => c.Id == cardId);
            if (card == null || !Accepts(card, move)) throw new RuleViolation("Карта не підходить.");
            Deck.Play(white, card);
        }
        else Deck.Draw(white);

        Position = Position.Apply(move);
        Ward = card?.Effect == "Ward" ? move.To : null;
        Silenced = card?.Effect == "Silence";
        bool check = Position.InCheck(!white);
        History.Add(new Turn(white, code, card, check));
        var replies = CardRules.Replies(Position, Ward);
        int visits = RecordPosition(replies);
        if (replies.Count == 0) Result = check ? Win(white, "mate") : "draw:stalemate";
        else if (Position.Insufficient()) Result = "draw:material";
        else if (Position.Quiet >= 100) Result = "draw:fifty";
        else if (visits >= 3) Result = "draw:repeat";
    }

    private int RecordPosition(List<Move> replies)
    {
        // Повтори рахуємо за дошкою, незалежно від карт у руках.
        int ep = replies.Any(m => m.To == Position.Passant && "Pp".Contains(Position.Board[m.From])) ? Position.Passant : -1;
        string key = $"{Position.Board}/{Position.White}/{Position.Rights}/{ep}";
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
