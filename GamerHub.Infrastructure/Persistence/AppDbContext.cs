using GamerHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GamerHub.Infrastructure.Persistence;

public sealed class ExcludedExecutable
{
    public required string Path { get; set; }
}

public class AppDbContext : DbContext
{
    public DbSet<ExcludedExecutable> ExcludedExecutables => Set<ExcludedExecutable>();
    public DbSet<Game> Games => Set<Game>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<GalleryFolder> GalleryFolders => Set<GalleryFolder>();
    public DbSet<Screenshot> Screenshots => Set<Screenshot>();
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ExcludedExecutable>().HasKey(e => e.Path);
        modelBuilder.Entity<ExcludedExecutable>().Property(e => e.Path).UseCollation("NOCASE");
        modelBuilder.Entity<Game>().Property(game => game.ExecutablePath).UseCollation("NOCASE");
        modelBuilder.Entity<Game>().HasIndex(game => game.ExecutablePath).IsUnique().HasFilter("\"ExecutablePath\" <> ''");

        modelBuilder.Entity<Screenshot>().HasOne(s => s.Game).WithMany(g => g.Screenshots)
            .HasForeignKey(s => s.GameId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Screenshot>().HasOne(s => s.GalleryFolder).WithMany(f => f.Screenshots)
            .HasForeignKey(s => s.GalleryFolderId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Screenshot>().ToTable(t => t.HasCheckConstraint("CK_Screenshots_Owner",
            "(GameId IS NULL) <> (GalleryFolderId IS NULL)"));

        // SQLite timestamps have no time zone. All journal timestamps are stored in UTC.
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
        {
            if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                property.SetValueConverter(new ValueConverter<DateTime, DateTime>(
                    value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc)));
        }
    }
}
