using ChessUno.Core;
using ChessUno.Core.Cards;
using ChessUno.Core.Chess;
using ChessUno.Infrastructure;

namespace ChessUno.Api;

public record Guest(string Nickname, int BaseSeconds = 60, int Increment = 0, bool PerMove = true);
public record Command(int Version, string Type, string? Move = null, string? Choice = null);
public record PlayerView(int Number, string Nickname, bool White, bool WantsRematch);
public record GameView(int Round, string Board, bool WhiteTurn, bool Check,
    int Series, int Remaining, int Total, string? Choice, bool Swapped, Card? Top, int Stock,
    string[] Options, List<Turn> History, string? Result);
public record RoomView(string Code, int Version, int You, PlayerView[] Players, GameView? Game, ClockView Clock)
{
    /// <summary>Формує знімок для конкретного місця. Reverse змінює колір, але не власника токена.</summary>
    public static RoomView For(Room room, int seat, Match? match)
    {
        int number = room.Rounds.MaxBy(r => r.Number)?.Number ?? 1;
        bool white = match?.IsWhite(seat, number) ?? seat == number % 2;
        var players = room.Seats.OrderBy(s => s.Number)
            .Select(s => new PlayerView(s.Number, s.Nickname, match?.IsWhite(s.Number, number) ?? s.Number == number % 2, s.WantsRematch))
            .ToArray();
        GameView? game = null;
        if (match != null)
        {
            var p = match.Position;
            var deck = match.Deck;
            // Порядок закритої колоди залишається на сервері.
            game = new(number, p.Board, p.White, p.InCheck(p.White), match.Series, match.Remaining, match.Total, match.Choice,
                match.Swapped, match.ActiveCard, deck.Stock.Count,
                RoomClock.Paused(room) ? [] : match.Options(white), match.History, match.Result);
        }
        return new(room.Code, room.Version, seat, players, game, RoomClock.View(room, match, number));
    }
}
