using GamerHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GamerHub.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public DbSet<Game> Games => Set<Game>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Screenshot> Screenshots => Set<Screenshot>();
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Game>().Property(game => game.ExecutablePath).UseCollation("NOCASE");
        modelBuilder.Entity<Game>().HasIndex(game => game.ExecutablePath).IsUnique();

        // SQLite timestamps have no time zone. All journal timestamps are stored in UTC.
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
        {
            if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                property.SetValueConverter(new ValueConverter<DateTime, DateTime>(
                    value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc)));
        }
    }
}