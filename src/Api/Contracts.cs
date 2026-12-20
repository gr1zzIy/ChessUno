using RookFlux.Core;
using RookFlux.Core.Cards;
using RookFlux.Core.Chess;
using RookFlux.Infrastructure;

namespace RookFlux.Api;

public record Guest(string Nickname);
public record Command(int Version, string Type, string? Move = null, int? CardId = null);
public record PlayerView(int Number, string Nickname, bool White, bool WantsRematch);
public record GameView(int Round, string Board, bool WhiteTurn, bool Check,
    int? Ward, bool Silenced, Card Top, List<Card> Hand, int OpponentCount, int Stock,
    Option[] Options, List<Turn> History, string? Result);
public record RoomView(string Code, int Version, int You, PlayerView[] Players, GameView? Game)
{
    public static RoomView For(Room room, int seat, Match? match)
    {
        int number = room.Rounds.MaxBy(r => r.Number)?.Number ?? 1;
        bool white = seat == number % 2;
        var players = room.Seats.OrderBy(s => s.Number)
            .Select(s => new PlayerView(s.Number, s.Nickname, s.Number == number % 2, s.WantsRematch))
            .ToArray();
        GameView? game = null;
        if (match != null)
        {
            var p = match.Position;
            var deck = match.Deck;
            // Зі схованих карт суперника віддаємо лише кількість.
            game = new(number, p.Board, p.White, p.InCheck(p.White), match.Ward, match.Silenced,
                deck.Pile[^1], deck.Hand(white), deck.Hand(!white).Count, deck.Stock.Count,
                match.Options(white), match.History, match.Result);
        }
        return new(room.Code, room.Version, seat, players, game);
    }
}
