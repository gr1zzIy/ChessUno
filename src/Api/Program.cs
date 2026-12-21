using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ChessUno.Infrastructure;

namespace ChessUno.Api;

public static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var config = builder.Configuration;
        string connection = config.GetConnectionString("Game") ?? new NpgsqlConnectionStringBuilder
        {
            Host = config["DB_HOST"] ?? "localhost",
            Port = config.GetValue("DB_PORT", 5432),
            Database = "chessuno",
            Username = "chessuno",
            Password = config["POSTGRES_PASSWORD"]
        }.ConnectionString;
        builder.Services.AddDbContext<GameDb>(o => o.UseNpgsql(connection));

        builder.Services.AddSignalR(options =>
        {
            options.KeepAliveInterval = TimeSpan.FromSeconds(2);
            options.ClientTimeoutInterval = TimeSpan.FromSeconds(6);
        });
        builder.Services.AddScoped<ReconnectService>();
        builder.Services.AddSingleton<Presence>();
        builder.Services.AddSingleton<Notifications>();
        builder.Services.AddScoped<RoomAccess>();
        builder.Services.AddScoped<TurnHandler>();
        bool exporting = args is ["--export-openapi", _];
        if (!exporting) builder.Services.AddHostedService<TimeoutWorker>();
        else builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ApiErrors>();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(ApiDocumentation.Configure);
        builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
        {
            var origins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
            if (origins.Length > 0) policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
        }));

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseCors();
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.Headers.CacheControl = "no-store";
            await next();
        });
        app.UseSwagger();
        app.UseSwaggerUI(ui =>
        {
            ui.DocumentTitle = "ChessUno API";
            ui.SwaggerEndpoint("./chessuno/swagger.json", "ChessUno");
            ui.DisplayRequestDuration();
            ui.EnableFilter();
        });
        app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
        app.MapRooms();
        app.MapHub<RoomHub>("/hub/rooms");
        app.MapGet("/health", async (GameDb db, CancellationToken ct) =>
            await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "healthy" }) : Results.StatusCode(503))
            .WithName("Health").WithTags("Service").WithSummary("Перевірити доступність PostgreSQL")
            .WithDescription("Без токена. Повертає 200, якщо БД доступна, або 503.")
            .Produces(200).Produces(503);
        // Minimal API реєструє маршрути під час старту. Для експорту БД і таймер не потрібні.
        if (args is ["--export-openapi", var path])
        {
            await app.StartAsync();
            var provider = app.Services.GetRequiredService<ISwaggerProvider>();
            var document = provider.GetSwagger("chessuno");
            if (document.Paths.Count == 0) throw new InvalidOperationException("OpenAPI routes are missing.");
            await using var output = File.Create(path);
            await document.SerializeAsJsonAsync(output, OpenApiSpecVersion.OpenApi3_0);
            await app.StopAsync();
            return;
        }
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameDb>();
            await db.Database.MigrateAsync();
        }
        await app.RunAsync();
    }
}
