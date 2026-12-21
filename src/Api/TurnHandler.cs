using System.Text.Json;
using ChessUno.Core;
using ChessUno.Infrastructure;

namespace ChessUno.Api;

public sealed class TurnHandler(GameDb db, RoomAccess access)
{
    public async Task<RoomView> Execute(string code, string token, Command command, CancellationToken ct)
    {
        var received = DateTime.UtcNow;
        int seat = await access.Member(code, token, ct);
        var room = await access.Load(code, ct);
        // Клієнт надсилає версію прочитаного стану. Другий захист від гонки — concurrency token у БД.
        if (command.Version != room.Version) throw new RequestError(409, "Оновіть стан кімнати.");
        var match = RoomAccess.Current(room) ?? throw new RuleViolation("Очікуємо другого гравця.");
        var round = room.Rounds.Single();
        bool white = match.IsWhite(seat, round.Number);
        bool expired = RoomClock.Expire(room, match, round.Number, received);
        if (RoomClock.Paused(room))
            throw new RequestError(409, "Партія на паузі. Очікуємо відновлення зв’язку.");
        if (!expired && command.Type == "rematch")
        {
            if (match.Result == null) throw new RuleViolation("Партія триває.");
            var player = room.Seats.Single(s => s.Number == seat);
            if (player.WantsRematch) throw new RuleViolation("Ви вже запропонували реванш.");
            player.WantsRematch = true;
            if (room.Seats.All(s => s.WantsRematch))
            {
                foreach (var s in room.Seats) s.WantsRematch = false;
                match = RoomAccess.Begin(room, round.Number + 1);
            }
        }
        else
        {
            if (!expired)
            {
                if (command.Type == "resign") match.Resign(white);
                else if (command.Type == "choose") match.Choose(white, command.Choice);
                else if (command.Type == "move" && command.Move is { Length: 4 or 5 })
                    match.Play(white, command.Move);
                else throw new RequestError(400, "Невідома команда або формат ходу.");
                RoomClock.AfterCommand(room, match, round.Number, seat, command.Type, received);
            }
            round.State = JsonSerializer.Serialize(match);
            round.Result = match.Result;
            if (match.Result != null) round.Finished = DateTime.UtcNow;
        }
        room.Version++;
        await db.SaveChangesAsync(ct);
        return RoomView.For(room, seat, match);
    }
}
