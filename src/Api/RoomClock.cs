using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ChessUno.Core;
using ChessUno.Infrastructure;

namespace ChessUno.Api;

public record ClockView(int BaseSeconds, int Increment, bool PerMove, long[] Banks, int? ActiveSeat,
    DateTime? DeadlineUtc, DateTime ServerUtc, DateTime?[] ReconnectUntilUtc);

public static class RoomClock
{
    public static void Configure(Room room, Guest guest)
    {
        if (guest.BaseSeconds is < 0 or > 86400 || guest.Increment is < 0 or > 600 ||
            (guest.PerMove || guest.BaseSeconds == 0) && guest.Increment != 0)
            throw new RequestError(400, "Некоректні налаштування часу.");
        room.BaseSeconds = guest.BaseSeconds;
        room.Increment = guest.Increment;
        room.PerMove = guest.PerMove;
    }

    private static int Active(Match game, int round) =>
        game.IsWhite(0, round) == game.Position.White ? 0 : 1;

    public static ClockView View(Room room, Match? game, int round) =>
        new(room.BaseSeconds, room.Increment, room.PerMove, game?.Banks ?? [],
            game == null || game.Result != null || Paused(room) ? null : Active(game, round),
            room.DeadlineUtc, DateTime.UtcNow, [room.Reconnect0Utc, room.Reconnect1Utc]);

    public static void Start(Room room, Match game, int round)
    {
        game.Banks = [room.BaseSeconds * 1000L, room.BaseSeconds * 1000L];
        Schedule(room, game, round);
    }

    public static bool Paused(Room room) => room.Reconnect0Utc != null || room.Reconnect1Utc != null;

    // Зберігаємо невикористані мілісекунди. Повторний Watch не дає нового ліміту.
    public static void Pause(Room room, Match game, int round, DateTime now)
    {
        if (room.DeadlineUtc is not { } deadline) return;
        game.Banks[Active(game, round)] = Math.Max(0, (long)Math.Ceiling((deadline - now).TotalMilliseconds));
        room.DeadlineUtc = null;
    }

    public static void Schedule(Room room, Match game, int round)
    {
        room.DeadlineUtc = room.BaseSeconds == 0 || game.Result != null ? null :
            DateTime.UtcNow.AddMilliseconds(game.Banks[Active(game, round)]);
    }

    public static bool Expire(Room room, Match game, int round, DateTime now)
    {
        if (game.Result != null) return false;
        if (Paused(room))
        {
            // При двох розривах програє той, чий строк сплив першим.
            var first = room.Reconnect0Utc ?? DateTime.MaxValue;
            var second = room.Reconnect1Utc ?? DateTime.MaxValue;
            if (now < first && now < second) return false;
            game.Result = first == second ? "draw:disconnect" :
                game.IsWhite(first < second ? 0 : 1, round) ? "black:disconnect" : "white:disconnect";
            room.Reconnect0Utc = room.Reconnect1Utc = null;
            return true;
        }
        if (room.DeadlineUtc is not { } deadline || now < deadline) return false;
        game.Banks[Active(game, round)] = 0;
        game.Result = game.Position.White ? "black:timeout" : "white:timeout";
        room.DeadlineUtc = null;
        return true;
    }

    public static void AfterCommand(Room room, Match game, int round, int actor, string type, DateTime received)
    {
        if (room.DeadlineUtc is not { } deadline) return;
        // Вибір джокера зберігає поточний дедлайн, навіть при обміні кольорами.
        if (type == "choose" && game.Result == null) return;
        int seat = type == "resign" ? Active(game, round) : actor;
        long left = Math.Max(0, (long)Math.Ceiling((deadline - received).TotalMilliseconds));
        game.Banks[seat] = game.Result != null ? left : room.PerMove
            ? room.BaseSeconds * 1000L : left + room.Increment * 1000L;
        Schedule(room, game, round);
    }
}

public sealed class TimeoutWorker(IServiceScopeFactory scopes, Notifications notifications,
    ILogger<TimeoutWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<GameDb>();
                var access = scope.ServiceProvider.GetRequiredService<RoomAccess>();
                var now = DateTime.UtcNow;
                var codes = await db.Rooms.Where(r => r.DeadlineUtc <= now ||
                        r.Reconnect0Utc <= now || r.Reconnect1Utc <= now)
                    .OrderBy(r => r.DeadlineUtc).Take(100).Select(r => r.Code).ToListAsync(ct);
                foreach (var code in codes)
                {
                    var room = await access.Load(code, ct);
                    var round = room.Rounds.Single();
                    var game = RoomAccess.Current(room)!;
                    if (!RoomClock.Expire(room, game, round.Number, now)) continue;
                    round.State = JsonSerializer.Serialize(game);
                    round.Result = game.Result;
                    round.Finished = now;
                    room.Version++;
                    try { await db.SaveChangesAsync(ct); }
                    catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); continue; }
                    await notifications.Changed(RoomView.For(room, 0, game));
                }
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "Failed to process expired clocks");
            }
        }
    }
}
