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
        var home = _services.GetRequiredService<MainViewModel>();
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
        Assert.Equal("Host", home.Featured?.Title);
        await using var db = await _factory.CreateDbContextAsync();
        Assert.Single(await db.Sessions.ToListAsync());
    }

    [Fact]
    public async Task GameEditsPreserveHistoryAndRefreshLibraryFilters()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Old name", ExecutablePath = "play.exe" };
        store.SaveGame(game);
        var start = DateTime.UtcNow.AddMinutes(-2);
        var session = Guid.NewGuid();
        await _repository.SaveSessionAsync(session, game.Id, start, start.AddSeconds(112));
        store.RateSession(session, 5, "  Great  ");
        game.Title = "New name";
        game.Collection = "Weekend";
        game.Review = "Review";
        game.Score = 9;
        game.IsFavorite = true;
        store.SaveGame(game);
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.Query = "NEW";
        vm.Filter = "• Weekend";
        var saved = Assert.Single(vm.Library);
        Assert.Equal(112, saved.Data.TotalPlayTimeSeconds);
        Assert.Equal<byte?>(9, saved.Data.Score);
        Assert.Equal("Great", Assert.Single(vm.History).Entry.Comment);
        vm.Filter = "♥ Избранное";
        Assert.Single(vm.Library);
        vm.HideCommand.Execute(saved);
        Assert.Empty(vm.Library);
        Assert.Empty(vm.VisibleHistory);
        vm.Filter = "Скрытые";
        vm.HideCommand.Execute(Assert.Single(vm.Library));
        Assert.Single(vm.VisibleHistory);
    }

    [Fact]
    public void AlbumAndPhotoStarsArePersisted()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Game", ExecutablePath = "one.exe" };
        store.SaveGame(game);
        store.AddPhoto(game.Id, "first.png");
        store.AddPhoto(game.Id, "second.png");
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.Album = Assert.Single(vm.Albums).Preview.Game.Id;
        Assert.Equal(2, vm.Gallery.Count());
        vm.FavoritePhotoCommand.Execute(vm.Gallery.First());
        vm.StarsOnly = true;
        Assert.True(Assert.Single(vm.Gallery).Image.IsFavorite);
        Assert.Single(store.Read().Single().Screenshots, p => p.IsFavorite);
    }

    [Fact]
    public void MidnightSplitsTimeAcrossLocalDays()
    {
        var midnight = new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Local);
        var play = new Play(new GameCard(new Game()), new Session
        {
            StartTime = midnight.AddMinutes(-4).ToUniversalTime(),
            EndTime = midnight.AddMinutes(6).ToUniversalTime()
        });
        Assert.Equal(240, Activity.Seconds([play], midnight.AddDays(-1)));
        Assert.Equal(360, Activity.Seconds([play], midnight));
    }

    [Fact]
    public void OptionsSurviveRestartWithoutCopyingApiKey()
    {
        var settings = _services.GetRequiredService<Preferences>();
        settings.Tray = false;
        settings.Capture = true;
        settings.Save(_root.FullName);
        var loaded = Preferences.Load(new ConfigurationBuilder().Build(), _root.FullName);
        Assert.True(loaded.Capture);
        Assert.False(loaded.Tray);
        Assert.False(loaded.Steam);
        Assert.Equal(_root.FullName, loaded.Folder);
    }

    [Fact]
    public void ScannerSeparatesLauncherFromGameAndSkipsTools()
    {
        var root = _root.CreateSubdirectory("Example Adventure (2024)");
        var bin = root.CreateSubdirectory(@"Example\Binaries\Win64");
        var launch = Path.Combine(root.FullName, "Example.exe");
        var game = Path.Combine(bin.FullName, "Example-Win64-Shipping.exe");
        File.WriteAllText(launch, "");
        File.WriteAllText(game, "");
        var other = _root.CreateSubdirectory("Other");
        File.WriteAllText(Path.Combine(other.FullName, "setup.exe"), "");
        File.WriteAllText(Path.Combine(other.FullName, "OtherInstaller.exe"), "");
        var scanner = _services.GetRequiredService<LocalFolderScannerService>();
        var result = Assert.Single(scanner.ScanDirectory(_root.FullName));
        Assert.Equal("Example Adventure", result.Title);
        Assert.Equal(game, result.ExecutablePath);
        Assert.Equal(launch, result.LaunchPath);
    }

    [Fact]
    public void MatchCoversByTitleInsteadOfResultPosition()
    {
        Assert.Equal<int?>(2, SteamGridDbService.SelectGame("Baldur's Gate 3",
            [(1, "Baldur's Gate 3 Toolkit"), (2, "Baldur’s Gate III")]));
        Assert.Equal<int?>(4, SteamGridDbService.SelectGame("Overcooked 2",
            [(3, "Overcooked"), (4, "Overcooked! 2")]));
        Assert.Null(SteamGridDbService.SelectGame("Far Cry 4", [(5, "Far Cry 4 - Editor")]));
    }

    [Fact]
    public void DiscoveryExcludesUtilitiesAndNormalizesSeparators()
    {
        Assert.True(GameDiscovery.IsUtility("Telegram Desktop", @"E:\apps\Telegram.exe"));
        Assert.True(GameDiscovery.IsUtility("OBS Studio", @"E:\apps\obs.exe"));
        Assert.True(GameDiscovery.IsUtility("SteamVR", "tool.exe"));
        Assert.False(GameDiscovery.IsUtility("Portal", "portal.exe"));
        Assert.Equal(GameDiscovery.Key(@"E:\steam\apps\play.exe"), GameDiscovery.Key(@"e:/steam\apps\play.exe"), true);
    }

    [Fact]
    public void TierListsSurviveRestartAndDoNotShareRanks()
    {
        var store = _services.GetRequiredService<JournalStore>();
        store.SaveGame(new Game { Title = "Game", ExecutablePath = "game.exe" });
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.CreateListCommand.Execute(null);
        vm.Picked = vm.Games.Single();
        vm.AssignCommand.Execute("S");
        Assert.Single(vm.Rows.First().Cards);
        vm.CreateListCommand.Execute(null);
        Assert.Single(vm.Unranked);
        var saved = new TierStore(store.Root).Read();
        Assert.Equal("S", saved.First().Ranks.Values.Single());
        Assert.Empty(saved.Last().Ranks);
    }

    [Fact]
    public void FolderSurvivesRenamingAndMoodUsesRatedSessions()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Test: game?", ExecutablePath = "game.exe" };
        store.SaveGame(game);
        var folder = store.ImageFolder(game.Id);
        Assert.True(Directory.Exists(folder));
        store.AddPhoto(game.Id, Path.Combine(folder, "shot.png"));
        game.Title = "Renamed";
        store.SaveGame(game);
        Assert.Equal(folder, store.ImageFolder(game.Id));
        using var db = _factory.CreateDbContext();
        foreach (byte? score in new byte?[] { 3, 5, null })
        {
            var time = DateTime.Today.AddHours(12).ToUniversalTime();
            db.Sessions.Add(new Session { GameId = game.Id, StartTime = time, EndTime = time.AddSeconds(50), Rating = score });
        }
        db.SaveChanges();
        var model = _services.GetRequiredService<MainViewModel>();
        Assert.Equal(42, model.Calendar.Count());
        Assert.Equal("🙂", model.Calendar.Single(day => day.Today).Face);
        Assert.Equal(3, model.StartHours.Sum(c => c.Value));
        Assert.Equal(2, model.ScoreCounts.Sum(c => c.Value));
    }

    [Fact]
    public void CaptureShortcutSupportsSingleKeyAndCombinations()
    {
        var settings = _services.GetRequiredService<Preferences>();
        Assert.Equal("Scroll Lock", settings.Shortcut.ToString());
        settings.Shortcut = new CaptureShortcut(0x79, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Alt);
        settings.Save(_root.FullName);
        var loaded = Preferences.Load(new ConfigurationBuilder().Build(), _root.FullName);
        Assert.Equal("Ctrl + Alt + F10", loaded.Shortcut.ToString());
    }

    public void Dispose()
    {
        _services.Dispose();
        _root.Delete(true);
    }
}
