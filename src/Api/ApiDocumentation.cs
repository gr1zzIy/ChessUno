using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ChessUno.Api;

/// <summary>Контракт для Swagger UI і генераторів клієнта. Приклади використовують публічні JSON-імена.</summary>
public static class ApiDocumentation
{
    public static void Configure(SwaggerGenOptions options)
    {
        options.SwaggerDoc("chessuno", new OpenApiInfo
        {
            Title = "ChessUno", Version = "current",
            Description = """
                ### Перша партія у Swagger
                1. Відкрий Swagger у двох окремих вікнах. У кожному виконай **POST /api/auth/token**.
                2. Натисни **Authorize** у кожному вікні. Встав тільки свій **accessToken** без префікса Bearer.
                3. У першому вікні створи кімнату. Скопіюй **code** до запиту **join** у другому.
                4. Виконай **GET /api/rooms/current**. Поле **you** визначає місце, а **players[].white** — колір.
                5. Передавай поточну **version** і хід із **game.options**. Якщо випав Wild, спочатку надішли **choose**.
                6. Після кожної команди перечитай стан у другому вікні. При 409 отримай актуальну версію перед наступною дією.

                ### Події для вебклієнта
                SignalR **/hub/rooms** → **Watch(code, token)** після кожного підключення.
                **Changed(version)** означає, що потрібно перечитати кімнату. **Online(seats)** містить номери підключених місць.
                Після втрати останнього з’єднання місця під час гри є 10 секунд на повторний Watch.
                Swagger працює через REST. Для перевірки обриву потрібен клієнт SignalR.
                """
        });
        options.AddSecurityDefinition("Guest", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http, Scheme = "bearer",
            Description = "Отримай accessToken через POST /api/auth/token. Встав значення без Bearer."
        });
        options.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Guest", doc)] = []
        });
        options.SupportNonNullableReferenceTypes();
        options.SchemaFilter<ContractDescriptions>();
        options.OperationFilter<EndpointExamples>();
    }
}

public sealed class EndpointExamples : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        // Публічні методи не успадковують глобальну вимогу Bearer.
        if (operation.OperationId is "IssueToken" or "Health") operation.Security = [];
        if (operation.RequestBody?.Content?.TryGetValue("application/json", out var body) != true ||
            body is not OpenApiMediaType media) return;
        var examples = new Dictionary<string, IOpenApiExample>();
        void Add(string key, string label, string json) =>
            examples[key] = new OpenApiExample { Summary = label, Value = JsonNode.Parse(json) };
        switch (operation.OperationId)
        {
            case "CreateRoom":
                Add("untimed", "Без часу для ручної перевірки", """{"nickname":"Olena","baseSeconds":0}""");
                Add("move", "60 секунд на хід", """{"nickname":"Olena","baseSeconds":60,"perMove":true}""");
                Add("blitz", "Бліц 3+2", """{"nickname":"Olena","baseSeconds":180,"increment":2,"perMove":false}""");
                break;
            case "JoinRoom":
                Add("guest", "Другий гравець", """{"nickname":"Taras"}""");
                break;
            case "SendCommand":
                Add("move", "Звичайний хід", """{"version":2,"type":"move","move":"e2e4"}""");
                Add("drop", "Виставити пішака", """{"version":2,"type":"move","move":"P@e3"}""");
                Add("promote", "Перетворити пішака", """{"version":28,"type":"move","move":"e7e8q"}""");
                Add("choose", "Джокер → обмін", """{"version":2,"type":"choose","choice":"Reverse"}""");
                Add("resign", "Здатися", """{"version":3,"type":"resign"}""");
                Add("rematch", "Запропонувати або прийняти реванш", """{"version":4,"type":"rematch"}""");
                break;
        }
        if (examples.Count > 0) media.Examples = examples;
    }
}

/// <summary>Пояснення полів, що мають ігрову семантику понад їхні JSON-типи.</summary>
public sealed class ContractDescriptions : ISchemaFilter
{
    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema is not OpenApiSchema model || model.Properties == null) return;
        void Describe(string name, string text)
        {
            if (model.Properties.TryGetValue(name, out var prop) && prop is OpenApiSchema field)
                field.Description = text;
        }

        if (context.Type == typeof(Guest) || context.Type == typeof(JoinRequest))
        {
            model.Required = new HashSet<string> { "nickname" };
            Describe("nickname", "Видиме ім’я гравця, від 1 до 24 символів.");
            Describe("baseSeconds", "0 вимикає годинник. Типово 60. Максимум 86400.");
            Describe("increment", "Бонус у секундах за завершений хід. Лише для режиму на партію.");
            Describe("perMove", "true — на кожен хід, false — на партію.");
        }
        if (context.Type == typeof(Command))
        {
            model.Required = new HashSet<string> { "version", "type" };
            Describe("type", "move, choose, resign або rematch.");
            Describe("move", "Точний рядок з game.options, тільки для move.");
            Describe("choice", "Skip, Reverse або PlusTwo, тільки для choose.");
        }
        Describe("version", "Версія стану кімнати. Змінюється також під час паузи та повернення.");
        Describe("you", "Номер твого місця. 1 — автор кімнати, 0 — гість.");
        Describe("board", "Рядок із 64 символів від a1 до h8. Крапка — порожня клітинка.");
        Describe("whiteTurn", "Активний колір. Зістав із players[].white після кожної відповіді.");
        Describe("options", "Допустимі ходи поточного гравця. До вибору дії джокера список порожній.");
        Describe("banks", "Залишки у мілісекундах за номером місця. Для активного використовуй deadlineUtc.");
        Describe("reconnectUntilUtc", "Дедлайни повернення за номером місця. null означає відсутність паузи для місця.");
        Describe("result", "null під час гри. Після завершення — переможець або draw і причина, наприклад white:disconnect.");
    }
}
