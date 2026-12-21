using Microsoft.EntityFrameworkCore;

namespace ChessUno.Infrastructure;

public sealed class Room
{
    public required string Code { get; set; }
    public int Version { get; set; }
    public int BaseSeconds { get; set; }
    public int Increment { get; set; }
    public bool PerMove { get; set; }
    public DateTime? DeadlineUtc { get; set; }
    public DateTime? Reconnect0Utc { get; set; }
    public DateTime? Reconnect1Utc { get; set; }
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public List<Seat> Seats { get; set; } = [];
    public List<Round> Rounds { get; set; } = [];
}

public sealed class Seat
{
    public required string RoomCode { get; set; }
    public int Number { get; set; }
    public required string Nickname { get; set; }
    public required string TokenHash { get; set; }
    public bool WantsRematch { get; set; }
}

public sealed class Round
{
    public required string RoomCode { get; set; }
    public int Number { get; set; }
    public required string State { get; set; }
    public DateTime Started { get; set; } = DateTime.UtcNow;
    public DateTime? Finished { get; set; }
    public string? Result { get; set; }
}

public sealed class GameDb(DbContextOptions<GameDb> options) : DbContext(options)
{
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Seat> Seats => Set<Seat>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var rooms = model.Entity<Room>();
        rooms.HasKey(x => x.Code);
        rooms.HasIndex(x => x.DeadlineUtc).HasFilter("\"DeadlineUtc\" IS NOT NULL");
        rooms.HasIndex(x => x.Reconnect0Utc).HasFilter("\"Reconnect0Utc\" IS NOT NULL");
        rooms.HasIndex(x => x.Reconnect1Utc).HasFilter("\"Reconnect1Utc\" IS NOT NULL");
        rooms.Property(x => x.Code).HasMaxLength(8);
        // Один запис кімнати координує одночасні ходи, завершення часу та повторне підключення.
        rooms.Property(x => x.Version).IsConcurrencyToken();
        rooms.HasMany(x => x.Seats).WithOne().HasForeignKey(x => x.RoomCode);
        rooms.HasMany(x => x.Rounds).WithOne().HasForeignKey(x => x.RoomCode);

        var seats = model.Entity<Seat>();
        seats.HasKey(x => new { x.RoomCode, x.Number });
        seats.Property(x => x.Nickname).HasMaxLength(24);
        seats.Property(x => x.TokenHash).HasMaxLength(64);
        seats.HasIndex(x => x.TokenHash).IsUnique();

        var rounds = model.Entity<Round>().ToTable("Rounds");
        rounds.HasKey(x => new { x.RoomCode, x.Number });
        rounds.Property(x => x.State).HasColumnType("jsonb");
        rounds.HasIndex(x => x.RoomCode).IsUnique().HasFilter("\"Finished\" IS NULL");
    }
}
