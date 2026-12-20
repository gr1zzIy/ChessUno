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

        var app = builder.Build();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameDb>();
            await db.Database.MigrateAsync();
        }
        await app.RunAsync();
    }
}
