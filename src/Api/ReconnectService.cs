using System.Text.Json;
using ChessUno.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ChessUno.Api;

/// <summary>Фіксує паузу тільки після втрати останнього з’єднання місця.</summary>
public sealed class ReconnectService(GameDb db, RoomAccess access, Presence presence, Notifications notifications)
{
    public async Task Sync(string code, int seat)
    {
        // Швидке повернення може відбутися до запису факту розриву.
        // Серіалізуємо обидві події, щоб остання побачила вже збережену паузу.
        var observed = DateTime.UtcNow;
        var gate = presence.Gate(code);
        await gate.WaitAsync();
        try { await Apply(code, seat, observed); }
        finally { gate.Release(); }
    }

    private async Task Apply(string code, int seat, DateTime observed)
    {
        // Watch і OnDisconnected можуть перетнутися з ходом чи таймером.
        // При конфлікті читаємо актуальну кімнату й повторно перевіряємо присутність.
        for (int attempt = 0; ; attempt++)
        {
            db.ChangeTracker.Clear();
            var room = await access.Load(code, CancellationToken.None);
            if (RoomAccess.Current(room) is not { Result: null } game) return;
            var round = room.Rounds.Single();
            bool online = presence.Online(code).Contains(seat);
            var until = seat == 0 ? room.Reconnect0Utc : room.Reconnect1Utc;
            if (online == (until == null)) return;

            if (!RoomClock.Expire(room, game, round.Number, observed))
            {
                if (!RoomClock.Paused(room)) RoomClock.Pause(room, game, round.Number, observed);
                DateTime? deadline = online ? null : observed.AddSeconds(10);
                if (seat == 0) room.Reconnect0Utc = deadline;
                else room.Reconnect1Utc = deadline;
                if (!RoomClock.Paused(room)) RoomClock.Schedule(room, game, round.Number);
            }
            round.State = JsonSerializer.Serialize(game);
            round.Result = game.Result;
            if (game.Result != null) round.Finished = DateTime.UtcNow;
            room.Version++;
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) when (attempt < 4) { continue; }
            await notifications.Changed(RoomView.For(room, seat, game));
            return;
        }
    }
}
