using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ChessUno.Core;
using ChessUno.Infrastructure;

namespace ChessUno.Api;

public record ClockView(int BaseSeconds, int Increment, bool PerMove, long[] Banks, int? ActiveSeat,
    DateTime? DeadlineUtc, DateTime ServerUtc);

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
            game == null || game.Result != null ? null : Active(game, round), room.DeadlineUtc, DateTime.UtcNow);

    public static void Start(Room room, Match game, int round)
    {
        game.Banks = [room.BaseSeconds * 1000L, room.BaseSeconds * 1000L];
        Schedule(room, game, round);
    }

    private static void Schedule(Room room, Match game, int round)
    {
        room.DeadlineUtc = room.BaseSeconds == 0 || game.Result != null ? null :
            DateTime.UtcNow.AddMilliseconds(game.Banks[Active(game, round)]);
    }

    public static bool Expire(Room room, Match game, int round, DateTime now)
    {
        if (game.Result != null || room.DeadlineUtc is not { } deadline || now < deadline) return false;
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
                var codes = await db.Rooms.Where(r => r.DeadlineUtc <= now)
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
