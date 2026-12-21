using Microsoft.OpenApi;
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
        builder.Services.AddHostedService<TimeoutWorker>();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ApiErrors>();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo { Title = "ChessUno", Version = "v1" });
            options.AddSecurityDefinition("Guest", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                Description = "Введіть 64 шістнадцяткові символи гостьового токена без префікса."
            });
            options.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Guest", doc)] = []
            });
        });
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
        app.UseSwaggerUI();
        app.MapRooms();
        app.MapHub<RoomHub>("/hub/rooms");
        app.MapGet("/health", async (GameDb db, CancellationToken ct) =>
            await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "healthy" }) : Results.StatusCode(503));
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameDb>();
            await db.Database.MigrateAsync();
        }
        await app.RunAsync();
    }
}
