using GamerHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GamerHub.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public DbSet<Game> Games => Set<Game>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Screenshot> Screenshots => Set<Screenshot>();
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
        
    }
}