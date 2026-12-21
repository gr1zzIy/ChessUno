using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ChessUno.Core;
using ChessUno.Infrastructure;

namespace ChessUno.Api;

public sealed class RequestError(int status, string message) : Exception(message)
{
    public int Status => status;
}

public sealed class RoomAccess(GameDb db)
{
    public static string Token(HttpRequest request)
    {
        string value = request.Headers.Authorization.ToString();
        return value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? value[7..] : "";
    }

    // У базі зберігаємо лише відбиток токена. З нього не відновлюємо втрачений секрет.
    private static string Hash(string token)
    {
        if (token is not { Length: 64 } || !token.All(char.IsAsciiHexDigit))
            throw new RequestError(401, "Потрібен токен гравця.");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    public async Task<RoomView> FindMine(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var code = await db.Seats.Where(s => s.TokenHash == hash).Select(s => s.RoomCode)
            .SingleOrDefaultAsync(ct) ?? throw new RequestError(404, "Токен ще не прив’язано до кімнати.");
        return await Read(code, token, ct);
    }

    public async Task<int> Member(string code, string token, CancellationToken ct)
    {
        string hash = Hash(token);
        return await db.Seats.Where(s => s.RoomCode == code && s.TokenHash == hash)
            .Select(s => (int?)s.Number).SingleOrDefaultAsync(ct)
            ?? throw new RequestError(403, "Немає доступу до кімнати.");
    }

    public async Task<Room> Load(string code, CancellationToken ct) =>
        await db.Rooms.Include(r => r.Seats)
            .Include(r => r.Rounds.OrderByDescending(g => g.Number).Take(1))
            .AsSingleQuery().SingleOrDefaultAsync(r => r.Code == code, ct)
            ?? throw new RequestError(404, "Кімнату не знайдено.");

    public static Match? Current(Room room) => room.Rounds.Count == 0 ? null :
        JsonSerializer.Deserialize<Match>(room.Rounds.Single().State) is { RulesVersion: 3 } game ? game
        : throw new RuleViolation("Ця кімната створена за старими правилами. Створи нову кімнату.");

    public async Task<RoomView> Read(string code, string token, CancellationToken ct)
    {
        int seat = await Member(code, token, ct);
        var room = await Load(code, ct);
        return RoomView.For(room, seat, Current(room));
    }

    public async Task<RoomView> Enter(string? code, Guest guest, string token, CancellationToken ct)
    {
        string hash = Hash(token);
        string name = guest.Nickname?.Trim() ?? "";
        if (name.Length is < 1 or > 24 || name.Any(char.IsControl))
            throw new RequestError(400, "Введіть нікнейм довжиною до 24 символів.");

        // Повтор після втрати відповіді повертає вже створене місце.
        var existing = await db.Seats.AsNoTracking().SingleOrDefaultAsync(s => s.TokenHash == hash, ct);
        if (existing != null)
        {
            if (code != null && code != existing.RoomCode) throw new RequestError(409, "Токен вже використано.");
            return await Read(existing.RoomCode, token, ct);
        }

        Room room;
        Match? match = null;
        if (code == null)
        {
            room = new Room { Code = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 8) };
            RoomClock.Configure(room, guest);
            db.Rooms.Add(room);
        }
        else
        {
            room = await Load(code, ct);
            if (room.Seats.Count != 1) throw new RequestError(409, "Кімната заповнена.");
            match = Begin(room, 1);
        }

        int seat = code == null ? 1 : 0;
        room.Seats.Add(new Seat { RoomCode = room.Code, Number = seat, Nickname = name, TokenHash = hash });
        room.Version++;
        await db.SaveChangesAsync(ct);
        return RoomView.For(room, seat, match);
    }

    public static Match Begin(Room room, int number)
    {
        var match = Match.Start();
        RoomClock.Start(room, match, number);
        room.Rounds.Add(new Round { RoomCode = room.Code, Number = number, State = JsonSerializer.Serialize(match) });
        return match;
    }
}
