
namespace RookFlux.Api;

public static class RoomRoutes
{
    public static void MapRooms(this WebApplication app)
    {
        var group = app.MapGroup("/api/rooms").WithTags("Rooms");
        group.MapPost("/", async (Guest guest, HttpRequest request, RoomAccess access, CancellationToken ct) =>
        {
            var view = await access.Enter(null, guest, RoomAccess.Token(request), ct);
            app.Logger.LogInformation("Room {Code} opened", view.Code);
            return TypedResults.Created($"/api/rooms/{view.Code}", view);
        }).WithName("CreateRoom");

        group.MapPost("/{code}/join", async (string code, Guest guest, HttpRequest request,
            RoomAccess access, Notifications notifications, CancellationToken ct) =>
        {
            var view = await access.Enter(code, guest, RoomAccess.Token(request), ct);
            await notifications.Changed(view);
            return view;
        }).WithName("JoinRoom");

        group.MapGet("/{code}", (string code, HttpRequest request, RoomAccess access, CancellationToken ct) =>
            access.Read(code, RoomAccess.Token(request), ct)).WithName("ReadRoom");

        group.MapPost("/{code}/commands", async (string code, Command command, HttpRequest request,
            TurnHandler handler, Notifications notifications, CancellationToken ct) =>
        {
            var view = await handler.Execute(code, RoomAccess.Token(request), command, ct);
            app.Logger.LogInformation("Room {Code} accepted {Command} at {Version}", code, command.Type, view.Version);
            await notifications.Changed(view);
            return view;
        }).WithName("SendCommand");
    }
}
