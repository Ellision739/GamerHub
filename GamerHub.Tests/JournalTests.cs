using GamerHub.Application.Interfaces;
using GamerHub.Domain.Entities;
using GamerHub.Infrastructure.Persistence;
using GamerHub.Infrastructure.Services;
using GamerHub.UI.Infrastructure;
using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.IO;

namespace GamerHub.Tests;

public sealed class JournalTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("JournalTests-");
    private readonly ServiceProvider _services;
    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly IGameRepository _repository;

    public JournalTests()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Library:GamesFolder"] = _root.FullName,
            ["Library:ScanSteam"] = "false"
        }).Build();

        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(config)
            .AddGamerHubUi($"Data Source={Path.Combine(_root.FullName, "test.db")};Pooling=False")
            .BuildServiceProvider();
        _factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        _repository = _services.GetRequiredService<IGameRepository>();
        using var db = _factory.CreateDbContext();
        db.Database.Migrate();
    }

    [Fact]
    public async Task RescanKeepsDistinctGamesWithIdenticalExecutableNames()
    {
        foreach (var title in new[] { "First", "Second" })
        {
            var dir = _root.CreateSubdirectory(title);
            File.WriteAllText(Path.Combine(dir.FullName, "unins000.exe"), "");
            var bin = dir.CreateSubdirectory("Binaries/Win64");
            File.WriteAllText(Path.Combine(bin.FullName, "game.exe"), "");
        }

        var scanner = _services.GetRequiredService<LibraryManagerService>();
        var imported = false;
        await scanner.ScanAndSyncLibraryAsync(default, () => imported = true);
        Assert.True(imported);
        await scanner.ScanAndSyncLibraryAsync(default);
        var games = (await _repository.GetAllAsync()).ToArray();
        Assert.Equal(2, games.Length);
        Assert.All(games, game =>
        {
            Assert.Equal("game", game.ExecutableName);
            Assert.True(File.Exists(game.ExecutablePath));
        });
    }

    [Fact]
    public async Task CheckpointsAreIdempotentAndPersistAcrossStartup()
    {
        var game = new Game { Title = "Test", ExecutablePath = "game.exe" };
        await _repository.AddAsync(game);
        await _repository.SetCoverAsync(game.Id, "first");
        await _repository.SetCoverAsync(game.Id, "second");
        var start = DateTime.UtcNow;
        var id = Guid.NewGuid();
        foreach (var seconds in new[] { 0, 30, 30, 49 })
            await _repository.SaveSessionAsync(id, game.Id, start, start.AddSeconds(seconds));
        await _repository.SaveSessionAsync(Guid.NewGuid(), game.Id, start.AddMinutes(2), start.AddSeconds(135));

        await using var db = await _factory.CreateDbContextAsync();
        await db.Database.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
        var saved = await db.Games.Include(g => g.Sessions).SingleAsync();
        Assert.Equal("first", saved.CoverUrl);
        Assert.Equal(64, saved.TotalPlayTimeSeconds);
        Assert.Equal(2, saved.TotalSessionsCount);
        Assert.Equal(2, saved.Sessions.Count);
        Assert.Equal(DateTimeKind.Utc, saved.LastPlayedAt!.Value.Kind);
        Assert.Equal(49, saved.Sessions.Single(s => s.Id == id).DurationSeconds);
    }

    [Fact]
    public async Task ClosingTrackerFlushesActiveSession()
    {
        var path = Environment.ProcessPath!;
        var wrong = Path.Combine(_root.FullName, Path.GetFileName(path));
        Assert.Null(new ProcessTracker().FindRunningGame([wrong]));
        await _repository.AddAsync(new Game { Title = "Host", ExecutablePath = path });
        var tracker = _services.GetRequiredService<IGameTrackerService>();
        var home = _services.GetRequiredService<HomeViewModel>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var started = false;
        tracker.GameChanged += (_, time) =>
        {
            if (time is null) return;
            started = home.IsGameRunning;
            stop.Cancel();
        };
        await tracker.RunAsync(stop.Token);
        Assert.True(started);
        Assert.False(home.IsGameRunning);
        Assert.Equal("Host", home.GameTitle);
        await using var db = await _factory.CreateDbContextAsync();
        Assert.Single(await db.Sessions.ToListAsync());
    }

    public void Dispose()
    {
        _services.Dispose();
        _root.Delete(true);
    }
}
