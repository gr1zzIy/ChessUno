using Microsoft.EntityFrameworkCore;
using Npgsql;
using RookFlux.Infrastructure;

namespace RookFlux.Api;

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
            Database = "rookflux",
            Username = "rookflux",
            Password = config["POSTGRES_PASSWORD"]
        }.ConnectionString;
        builder.Services.AddDbContext<GameDb>(o => o.UseNpgsql(connection));

        builder.Services.AddSignalR();
        builder.Services.AddSingleton<Presence>();
        builder.Services.AddSingleton<Notifications>();
        builder.Services.AddScoped<RoomAccess>();
        builder.Services.AddScoped<TurnHandler>();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ApiErrors>();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
        {
            var origins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
            if (origins.Length > 0) policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
        }));

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseCors();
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
