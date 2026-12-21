using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace ChessUno.Api;

// Тут лише активні з'єднання. Після рестарту клієнт повторює Watch.
public sealed class Presence
{
    private readonly ConcurrentDictionary<string, (string Code, int Seat)> connections = new();

    // Фіксована кількість блокувань не росте разом із числом завершених кімнат.
    private readonly SemaphoreSlim[] gates = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    public SemaphoreSlim Gate(string code) => gates[(int)((uint)code.GetHashCode() % gates.Length)];

    public void Add(string id, string code, int seat) => connections[id] = (code, seat);
    public (string Code, int Seat)? Remove(string id) => connections.TryRemove(id, out var value) ? value : null;
    public int[] Online(string code) => connections.Values.Where(c => c.Code == code)
        .Select(c => c.Seat).Distinct().ToArray();
}

public sealed class RoomHub(RoomAccess access, Presence presence, ReconnectService reconnect) : Hub
{
    public async Task Watch(string code, string token)
    {
        int seat;
        try { seat = await access.Member(code, token, Context.ConnectionAborted); }
        catch (RequestError) { throw new HubException("Доступ відхилено."); }
        string id = Context.ConnectionId;
        if (Context.Items.ContainsKey("room")) throw new HubException("З'єднання вже прив'язано.");
        await Groups.AddToGroupAsync(id, code);
        Context.Items["room"] = code;
        presence.Add(id, code, seat);
        await reconnect.Sync(code, seat);
        await Clients.Group(code).SendAsync("Online", presence.Online(code));
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (presence.Remove(Context.ConnectionId) is { } member)
        {
            await reconnect.Sync(member.Code, member.Seat);
            await Clients.Group(member.Code).SendAsync("Online", presence.Online(member.Code));
        }
        await base.OnDisconnectedAsync(exception);
    }
}

public sealed class Notifications(IHubContext<RoomHub> hub, ILogger<Notifications> log)
{
    public async Task Changed(RoomView view)
    {
        // Запис уже збережено. Збій розсилки не повинен скасувати відповідь.
        try { await hub.Clients.Group(view.Code).SendAsync("Changed", view.Version); }
        catch (Exception e) { log.LogWarning(e, "Room notification failed for {Code}", view.Code); }
    }
}
