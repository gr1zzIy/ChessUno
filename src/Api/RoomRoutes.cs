using System.Security.Cryptography;

namespace ChessUno.Api;

public record GuestToken(string AccessToken, string TokenType);
public record JoinRequest(string Nickname);

public static class RoomRoutes
{
    public static void MapRooms(this WebApplication app)
    {
        // Гостьовий секрет не створює місце до першого успішного create або join.
        app.MapPost("/api/auth/token", () =>
            TypedResults.Ok(new GuestToken(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), "Bearer")))
            .WithName("IssueToken").WithTags("Auth").WithSummary("Отримати новий гостьовий токен")
            .WithDescription("Без тіла запиту та авторизації. Скопіюй accessToken у Swagger Authorize. " +
                "Для REST передавай Authorization: Bearer <accessToken>. Повторний виклик створює інший секрет. " +
                "Для повернення використовуй початковий токен. Нікнейм і код кімнати не відновлюють місце.");

        var group = app.MapGroup("/api/rooms").WithTags("Rooms");
        group.MapGet("/current", (HttpRequest request, RoomAccess access, CancellationToken ct) =>
            access.FindMine(RoomAccess.Token(request), ct))
            .WithName("CurrentRoom").WithSummary("Знайти свою кімнату за токеном")
            .WithDescription("Повертає останній стан без введення коду. До створення або приєднання повертає 404.")
            .ProducesProblem(401).ProducesProblem(404).ProducesProblem(422);

        group.MapPost("/", async (Guest guest, HttpRequest request, RoomAccess access, CancellationToken ct) =>
        {
            var view = await access.Enter(null, guest, RoomAccess.Token(request), ct);
            app.Logger.LogInformation("Room {Code} opened", view.Code);
            return TypedResults.Created($"/api/rooms/{view.Code}", view);
        }).WithName("CreateRoom").WithSummary("Створити кімнату та зайняти місце 1")
            .WithDescription("nickname — 1–24 символи. baseSeconds — 0 без годинника або 1–86400 секунд. " +
                "perMove=true дає ліміт на кожен хід. Для бонусу increment (0–600 секунд) задай perMove=false. " +
                "До входу суперника game=null. Передай йому лише code. Повтор з тим самим токеном повертає свою кімнату.")
            .ProducesProblem(400).ProducesProblem(401).ProducesProblem(409);

        group.MapPost("/{code}/join", async (string code, JoinRequest guest, HttpRequest request,
            RoomAccess access, Notifications notifications, CancellationToken ct) =>
        {
            var view = await access.Enter(code, new Guest(guest.Nickname), RoomAccess.Token(request), ct);
            await notifications.Changed(view);
            return view;
        }).WithName("JoinRoom").WithSummary("Зайняти місце 0 і почати партію")
            .WithDescription("Введи 8 символів code від автора та власний nickname. Потрібен окремий токен. " +
                "Годинник стартує одразу. При повторному вході зі своїм токеном місце зберігається.")
            .ProducesProblem(400).ProducesProblem(401).ProducesProblem(404).ProducesProblem(409).ProducesProblem(422);

        group.MapGet("/{code}", (string code, HttpRequest request, RoomAccess access, CancellationToken ct) =>
            access.Read(code, RoomAccess.Token(request), ct)).WithName("ReadRoom")
            .WithSummary("Прочитати позицію, карту, історію та доступні ходи")
            .WithDescription("board — 64 символи від a1 до h8, великі літери позначають білих. " +
                "whiteTurn визначає активний колір. top=null при шаху. remaining — залишок ходів. " +
                "clock.banks містить мілісекунди за місцями. Для активного місця рахуй deadlineUtc − serverUtc. " +
                "reconnectUntilUtc містить строк відновлення для кожного місця або null. Під час паузи options порожній.")
            .ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(422);

        group.MapPost("/{code}/commands", async (string code, Command command, HttpRequest request,
            TurnHandler handler, Notifications notifications, CancellationToken ct) =>
        {
            var view = await handler.Execute(code, RoomAccess.Token(request), command, ct);
            app.Logger.LogInformation("Room {Code} accepted {Command} at {Version}", code, command.Type, view.Version);
            await notifications.Changed(view);
            return view;
        }).WithName("SendCommand").WithSummary("Зробити хід, обрати дію, здатися або запросити реванш")
            .WithDescription("""
                Підстав поточну **version** з RoomView. Приклади в меню запиту ілюструють формат.

                * **move** — передай точний рядок із game.options у move. Для +2 та +4 підтримується виставлення на кшталт P@e3.
                * **choose** — коли top.effect=Wild та choice=null, передай choice зі значенням Skip, Reverse або PlusTwo. Після цього перечитай колір і ходи.
                * **resign** — здатися незалежно від черги.
                * **rematch** — після завершення потрібна згода обох гравців.

                Після успіху використовуй новий RoomView. При 409 онови стан. При 422 прочитай detail помилки.
                """)
            .ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404)
            .ProducesProblem(409).ProducesProblem(422);
    }
}
