using GamerHub.Application.Interfaces;
using GamerHub.Domain.Entities;
using GamerHub.Domain.Enums;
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

    private sealed class OfflineHandler : System.Net.Http.HttpMessageHandler
    {
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken token)
            => Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
    }

    public JournalTests()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Library:GamesFolder"] = _root.FullName,
            ["Library:ScanSteam"] = "false"
        }).Build();

        var services = new ServiceCollection();
        services.AddHttpClient<SteamGenres>().ConfigurePrimaryHttpMessageHandler(() => new OfflineHandler());
        _services = services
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
    public void NotApplicableIsDistinctFromMissingAndCanBeReplaced()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Example" };
        store.SaveGame(game);
        store.UpdateScores(game.Id, """{"difficulty":7,"performance":8}""");
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.OpenCommand.Execute(vm.Games.Single());
        ReviewRow Story() => vm.ReviewRows.ElementAt(1);
        Assert.Null(Story().Score);
        Assert.False(Story().NotApplicable);
        Story().ToggleNotApplicable.Execute(null);
        vm.Reload();
        Assert.True(Story().NotApplicable);
        Assert.All(Story().Options, option => Assert.False(option.Filled || option.Selected));
        Story().Options.Last().Command.Execute(null);
        vm.Reload();
        Assert.False(Story().NotApplicable);
        Assert.True(Story().Options.Last().Selected);
        Story().ToggleNotApplicable.Execute(null);
        Story().ToggleNotApplicable.Execute(null);
        vm.Reload();
        Assert.Null(Story().Score);
        Assert.Equal(7, vm.ReviewRows.ElementAt(3).Score);
        Assert.Contains("\"performance\":8", store.Read().Single().ReviewScores);
        Assert.All(vm.TechnicalRows.SelectMany(r => r.Choices), option => Assert.False(option.Selected));
    }

    [Fact]
    public void OlderOnlineReviewsUseSharedCriteriaAndPreserveStoredAnswers()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "First", Review = "Note", Score = 9 };
        store.SaveGame(game);
        store.UpdateScores(game.Id, """{"$online":1,"balance":4,"difficulty":7,"teamwork":8,"netcode":6,"sound":0}""");
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.OpenCommand.Execute(vm.Games.Single());
        Assert.Equal(10, vm.ReviewRows.Count());
        Assert.Equal(7, vm.ReviewRows.ElementAt(3).Score);
        Assert.True(vm.ReviewRows.ElementAt(4).NotApplicable);
        Assert.Equal(2, vm.TechnicalRows[0].Choices.Length);
        Assert.Equal(3, vm.TechnicalRows[1].Choices.Length);
        Assert.Equal("Нет", vm.TechnicalRows[1].Choices[0].Label);
        vm.TechnicalRows[1].Choices[0].Command.Execute(null);
        vm.Reload();
        Assert.True(vm.TechnicalRows[1].Choices[0].Selected);
        var saved = store.Read().Single();
        Assert.Contains("netcode", saved.ReviewScores);
        Assert.Equal("Note", saved.Review);
        Assert.Equal((byte)9, saved.Score);
    }

    [Fact]
    public void TextOutlineAppendsWithoutReplacingSelectionAndUndoesAsOneEdit()
    {
        var vm = _services.GetRequiredService<MainViewModel>();
        var outlines = vm.ReviewOutlines;
        Assert.All(outlines, outline => Assert.DoesNotContain("?", outline.Preview));
        Exception? failure = null;
        var worker = new Thread(() =>
        {
            try
            {
                var editor = new System.Windows.Controls.RichTextBox();
                editor.ApplyTemplate();
                editor.Measure(new System.Windows.Size(650, 400));
                editor.Arrange(new System.Windows.Rect(0, 0, 650, 400));
                var doc = editor.Document;
                const string original = "Старый текст 🎮";
                UI.Views.Details.DetailsView.LoadNote(doc, original);
                editor.SelectAll();
                editor.Selection.ApplyPropertyValue(System.Windows.Documents.TextElement.FontWeightProperty, System.Windows.FontWeights.Bold);
                UI.Views.Details.DetailsView.AppendOutline(editor, outlines[0]);
                Assert.True(editor.Selection.IsEmpty);
                editor.Selection.Text = "Ответ";
                var encoded = UI.Views.Details.DetailsView.SerializeNote(doc);
                var restored = new System.Windows.Documents.FlowDocument();
                UI.Views.Details.DetailsView.LoadNote(restored, encoded);
                var text = new System.Windows.Documents.TextRange(restored.ContentStart, restored.ContentEnd).Text;
                Assert.StartsWith(original, text);
                Assert.Contains(outlines[0].Headings.Last(), text);
                Assert.True(text.IndexOf("Ответ") > text.IndexOf(outlines[0].Headings[0]));
                Assert.True(text.IndexOf("Ответ") < text.IndexOf(outlines[0].Headings[1]));
                var first = restored.Blocks.FirstBlock!;
                Assert.Equal(System.Windows.FontWeights.Bold, new System.Windows.Documents.TextRange(
                    first.ContentStart, first.ContentEnd).GetPropertyValue(System.Windows.Documents.TextElement.FontWeightProperty));
                Assert.True(editor.Undo(), "Undo the answer");
                Assert.True(editor.Undo(), "Undo the outline");
                Assert.Equal(original, new System.Windows.Documents.TextRange(doc.ContentStart, doc.ContentEnd).Text.Trim());
                doc.Blocks.Clear();
                UI.Views.Details.DetailsView.AppendOutline(editor, outlines[1]);
                Assert.Equal(outlines[1].Headings.Length * 2, doc.Blocks.Count);
                Assert.True(editor.Undo());
                Assert.Empty(new System.Windows.Documents.TextRange(doc.ContentStart, doc.ContentEnd).Text.Trim());
            }
            catch (Exception ex) { failure = ex; }
        });
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        worker.Join();
        Assert.Null(failure);
    }

    [Fact]
    public void ScreenshotTargetRequiresTheExactVisibleInstalledGameRegardlessOfOrder()
    {
        var first = new GameCard(new Game { Title = "First", ExecutablePath = @"C:\A\Game.exe" });
        var second = new GameCard(new Game { Title = "Second", ExecutablePath = @"C:\B\Game.exe" });
        var utility = new GameCard(new Game { Title = "Editor", ExecutablePath = @"C:\A\Notepad++.exe" });
        GameCard[] library = [first, second, utility];
        Assert.Equal(second.Id, CaptureShortcut.FindGame(library, @"c:\b\GAME.EXE"));
        Assert.Null(CaptureShortcut.FindGame(library, @"C:\C\Game.exe"));
        Assert.Null(CaptureShortcut.FindGame(library, utility.Data.ExecutablePath));
        Assert.Null(CaptureShortcut.FindGame(library, null));
        first.Data.Hidden = true;
        second.Data.MarkedRemoved = true;
        Assert.Null(CaptureShortcut.FindGame(library, first.Data.ExecutablePath));
        Assert.Null(CaptureShortcut.FindGame(library, second.Data.ExecutablePath));
    }

    [Fact]
    public void MasterpiecePersistsButDoesNotInflateTheTenPointAverage()
    {
        var store = _services.GetRequiredService<JournalStore>();
        store.SaveGame(new Game { Title = "Example", Score = GameCard.Masterpiece });
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.OpenCommand.Execute(vm.Games.Single());
        var rows = vm.ReviewRows.ToArray();
        Assert.Equal(10, rows.Length);
        Assert.All(rows, row => Assert.Equal("10+", row.Options.Last().Label));
        rows[^2].Options[9].Command.Execute(null);
        rows[^1].Options.Last().Command.Execute(null);
        vm.Reload();
        Assert.Equal(10, vm.ReviewRows.ElementAt(8).Score);
        Assert.True(vm.ReviewRows.Last().Options.Last().Selected);
        Assert.Contains("10+", vm.Selected!.Score);
        Assert.StartsWith("10", vm.MeanScore);
        vm.ReviewRows.Last().Options.Last().Command.Execute(null);
        vm.Reload();
        Assert.Null(vm.ReviewRows.Last().Score);
    }

    [Fact]
    public void AdultTagHasPriorityAndDoesNotDisplaceOtherGenres()
    {
        var tags = SteamGenres.PickMany(["RPG", "FPS", "Co-op", "Horror", "Simulation", "Story Rich", "Hentai", "NSFW"]);
        Assert.Equal(6, SteamGenres.Split(tags).Length);
        Assert.Equal("18+", SteamGenres.Split(tags)[0]);
        Assert.Equal(["18+", "RPG"], SteamGenres.Split("RPG; Хентай, 18+"));
        Assert.Null(SteamGenres.PickMany(["Violent", "Mature", "Nudity"]));
        Assert.False(SteamGenres.ExplicitTitle("2018+"));
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Example (18+)", Genre = "RPG" };
        store.SaveGame(game);
        Assert.Equal("18+, RPG", store.Read().Single().Genre);
        store.SaveGame(game);
        Assert.Equal("RPG", store.Read().Single().Genre);
    }

    [Fact]
    public async Task RescanCatchesExplicitTitleOfflineAndKeepsExistingGenres()
    {
        await _repository.AddAsync(new Game { Title = "Hentai Example", Genre = "RPG, Инди" });
        var scanner = _services.GetRequiredService<LibraryManagerService>();
        await scanner.ScanAndSyncLibraryAsync(default);
        var store = _services.GetRequiredService<JournalStore>();
        Assert.Equal("18+, RPG, Инди", store.Read().Single().Genre);
    }

    private sealed class StoreHandler(int descriptor) : System.Net.Http.HttpMessageHandler
    {
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken token)
        {
            var body = request.RequestUri!.AbsolutePath switch
            {
                "/api/storesearch/" => """{"items":[{"type":"app","id":123,"name":"Example"}]}""",
                "/api/appdetails" => """{"123":{"data":{"type":"game","content_descriptors":{"ids":[CODE]},"genres":[{"description":"RPG"}]}}}"""
                    .Replace("CODE", descriptor.ToString()),
                _ => descriptor == 0 ? string.Concat(Enumerable.Repeat("<a class='app_tag'>Action</a>", 12))
                    + "<a class='app_tag'>Hentai</a>" : "<html>Age check</html>"
            };
            return Task.FromResult(new System.Net.Http.HttpResponseMessage { Content = new System.Net.Http.StringContent(body) });
        }
    }

    [Theory]
    [InlineData(0, "18+, Экшен")]
    [InlineData(3, "18+, RPG")]
    [InlineData(4, "18+, RPG")]
    [InlineData(2, "RPG")]
    [InlineData(5, "RPG")]
    public async Task StoreUsesLateTagsOrCatalogDescriptors(int descriptor, string expected)
    {
        using var http = new System.Net.Http.HttpClient(new StoreHandler(descriptor)) { BaseAddress = new Uri("https://example.invalid/") };
        Assert.Equal(expected, await new SteamGenres(http).FindAsync("Example", default));
    }

    [Fact]
    public async Task HistoryPagesKeepAllSessionsInTotalsAndResetWithPeriod()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "History" };
        store.SaveGame(game);
        for (int i = 1; i <= 7; i++)
        {
            var start = DateTime.Today.AddDays(-i).AddHours(12).ToUniversalTime();
            await _repository.SaveSessionAsync(Guid.NewGuid(), game.Id, start, start.AddMinutes(5));
        }
        var vm = _services.GetRequiredService<MainViewModel>();
        var all = vm.PeriodHistory.ToArray();
        Assert.Equal(7, all.Length);
        Assert.Equal(all.Take(3), vm.PagedHistory);
        Assert.False(vm.HasNewerSessions);
        vm.OlderSessionsCommand.Execute(null);
        Assert.Equal(all.Skip(3).Take(3), vm.PagedHistory);
        Assert.Equal(7, vm.SessionCount);
        vm.OlderSessionsCommand.Execute(null);
        Assert.Equal(all.Last(), Assert.Single(vm.PagedHistory));
        Assert.False(vm.HasOlderSessions);
        vm.NewerSessionsCommand.Execute(null);
        Assert.Equal("2 / 3", vm.HistoryPageLabel);
        vm.Period = 1;
        Assert.Empty(vm.PagedHistory);
        Assert.False(vm.HasHistoryPages);
        vm.Period = 0;
        Assert.Equal(all.Take(3), vm.PagedHistory);
        store.DeleteGame(game.Id);
        vm.Reload();
        Assert.Empty(vm.PagedHistory);
        Assert.False(vm.HasHistoryPages);
    }

    [Fact]
    public async Task DeletingGamePreservesAlbumAndExcludesFileUntilManualAdd()
    {
        var dir = _root.CreateSubdirectory("TestGame");
        File.WriteAllText(Path.Combine(dir.FullName, "unins000.exe"), "");
        var path = Path.Combine(dir.CreateSubdirectory("Binaries/Win64").FullName, "game.exe");
        File.WriteAllText(path, "");
        var scanner = _services.GetRequiredService<LibraryManagerService>();
        var store = _services.GetRequiredService<JournalStore>();
        await scanner.ScanAndSyncLibraryAsync(default);
        var game = Assert.Single(store.Read());
        store.AddPhoto(game.Id, "first.png");
        await _repository.SaveSessionAsync(Guid.NewGuid(), game.Id, DateTime.UtcNow.AddMinutes(-3), DateTime.UtcNow);
        store.DeleteGame(game.Id);
        await scanner.ScanAndSyncLibraryAsync(default);
        Assert.Empty(store.Read());
        Assert.True(File.Exists(path));
        var album = Assert.Single(store.ReadFolders());
        Assert.Equal(game.Title, album.Name);
        Assert.Equal("first.png", Assert.Single(album.Screenshots).FilePath);
        using var db = _factory.CreateDbContext();
        Assert.Empty(db.Sessions);
        store.SaveGame(new Game { Title = "Readded", ExecutablePath = path });
        Assert.Empty(store.ExcludedPaths());
        Assert.Single(store.Read());
    }

    [Fact]
    public void RatingsSurviveEditingAndCanBeClearedIndependently()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Story", Score = 7 };
        store.SaveGame(game);
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.OpenCommand.Execute(vm.Games.Single());
        vm.ReviewRows.First().Options[9].Command.Execute(null);
        vm.ReviewRows.Last().Options[0].Command.Execute(null);
        game.Title = "Another title";
        store.SaveGame(game);
        vm.Reload();
        Assert.Equal(10, vm.ReviewRows.First().Score);
        Assert.Equal(1, vm.ReviewRows.Last().Score);
        vm.ReviewRows.First().Options[9].Command.Execute(null);
        vm.Reload();
        Assert.Null(vm.ReviewRows.First().Score);
        Assert.Equal(1, vm.ReviewRows.Last().Score);
        Assert.Equal((byte)7, vm.Games.Single().Data.Score);
    }

    [Fact]
    public void TodaySplitsSessionsAtLocalMidnightAndGroupsEachGame()
    {
        var today = new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Local);
        var first = new GameCard(new Game { Title = "First" });
        var other = new GameCard(new Game { Title = "Second" });
        Play Run(GameCard game, int start, int end) => new(game, new Session
        {
            StartTime = today.AddMinutes(start).ToUniversalTime(), EndTime = today.AddMinutes(end).ToUniversalTime()
        });
        var bars = MainViewModel.DailyBreakdown([Run(first, -10, 5), Run(other, 24, 26),
            Run(first, 30, 40), Run(other, -10, -5)], today);
        Assert.Equal(2, bars.Length);
        Assert.Equal(900, bars[0].Seconds);
        Assert.Equal(120, bars[1].Seconds);
        Assert.Equal(1020, bars[0].Max);
    }

    [Fact]
    public void ZoomPersistsSeparatelyForLibraryFoldersAndPhotos()
    {
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.CoverScale = 115;
        vm.GalleryScale = 75;
        vm.Album = Guid.NewGuid();
        vm.GalleryScale = 130;
        vm.Album = null;
        Assert.Equal(75, vm.GalleryScale);
        var prefs = Preferences.Load(new ConfigurationBuilder().Build(), vm.DataFolder);
        Assert.Equal(115, prefs.CoverScale);
        Assert.Equal(75, prefs.AlbumScale);
        Assert.Equal(130, prefs.PhotoScale);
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
    public void RestrictedGameRequiresUniqueNameAndWindow()
    {
        const string bond = @"D:\Games\[Action]\007 First Light\Retail\007FirstLight.exe";
        const string other = @"C:\Other\007FirstLight.exe";
        Assert.Equal(bond, ProcessTracker.Match([bond], bond.ToLowerInvariant(), false, false));
        Assert.Null(ProcessTracker.Match([bond], other, false, true));
        Assert.Null(ProcessTracker.Match([bond], null, false, true));
        Assert.Null(ProcessTracker.Match([bond], null, true, false));
        Assert.Null(ProcessTracker.Match([bond, other], null, true, true));
        Assert.Null(ProcessTracker.Match([@"D:\Game\Launcher.exe"], null, true, true));
        Assert.Equal(bond, ProcessTracker.Match([bond], null, true, true));
        Assert.False(ProcessTracker.MatchesPath((uint)Environment.ProcessId, bond));
        Assert.True(ProcessTracker.MatchesPath((uint)Environment.ProcessId, Environment.ProcessPath!));
    }

    [Fact]
    public async Task RatingAndEmojiNotesSurviveEditingAndClearingStars()
    {
        var game = new Game { Title = "007 First Light", ExecutablePath = @"C:\Games\007FirstLight.exe" };
        await _repository.AddAsync(game);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await _repository.SaveSessionAsync(id, game.Id, now.AddMinutes(-42), now);
        var store = _services.GetRequiredService<JournalStore>();
        const string note = "Захватывающее начало 🎮🔥";
        store.RateSession(id, 4, note);
        var play = new Play(new GameCard(game), store.Read().Single().Sessions.Single());
        Assert.Equal(note, play.Entry.Comment);
        Assert.Equal("★★★★☆", play.Rating);
        store.RateSession(id, null, note);
        var edited = store.Read().Single().Sessions.Single();
        Assert.Null(edited.Rating);
        Assert.Equal(note, edited.Comment);
        Assert.Equal(42 * 60, edited.DurationSeconds);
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

    private sealed class CheckpointTracker : IGameTrackerService
    {
        public event Action<Guid, Game, DateTime>? SessionSaved;
        public event Action<Game?, DateTime?>? GameChanged { add { } remove { } }
        public event Action<Guid>? SessionFinished { add { } remove { } }
        public event Action<string>? ScanStatus { add { } remove { } }
        public void Refresh(bool scan = false, bool notify = true) { }
        public Task RunAsync(CancellationToken token) => Task.CompletedTask;
        public void Save(Guid session, Game game, DateTime time) => SessionSaved?.Invoke(session, game, time);
    }

    [Fact]
    public async Task CheckpointUpdatesTimesWithoutRebuildingLibraryOrGallery()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Test" };
        store.SaveGame(game);
        store.AddPhoto(game.Id, "first.png");
        var tracker = new CheckpointTracker();
        var id = Guid.NewGuid();
        var start = DateTime.UtcNow;
        await _repository.SaveSessionAsync(id, game.Id, start, start);
        var vm = ActivatorUtilities.CreateInstance<MainViewModel>(_services, tracker);
        var games = vm.Games;
        var photos = vm.Photos;
        var play = Assert.Single(vm.History);
        var end = start.AddSeconds(90);
        var saved = await _repository.SaveSessionAsync(id, game.Id, start, end);
        tracker.Save(id, saved, end);
        Assert.Same(games, vm.Games);
        Assert.Same(photos, vm.Photos);
        Assert.Same(play, Assert.Single(vm.History));
        Assert.Equal(90, play.Entry.DurationSeconds);
        Assert.Equal(90, play.Game.Data.TotalPlayTimeSeconds);
        Assert.Equal(end, play.Entry.EndTime);
    }

    [Fact]
    public async Task UnchangedScanDoesNotRequestAFullReload()
    {
        var scanner = _services.GetRequiredService<LibraryManagerService>();
        var notified = false;
        await scanner.ScanAndSyncLibraryAsync(default, () => notified = true);
        Assert.False(notified);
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
        game.Hidden = true;
        store.SaveGame(game);
        vm.Reload();
        Assert.Empty(vm.Library);
        Assert.Empty(vm.VisibleHistory);
        Assert.DoesNotContain("Скрытые", vm.Filters);
        vm.HideCommand.Execute(Assert.Single(vm.HiddenGames));
        Assert.Empty(vm.HiddenGames);
        Assert.Single(vm.Library);
        Assert.Single(vm.VisibleHistory);
    }

    [Fact]
    public void LibraryPrefersInstalledGamesUntilAnotherSortIsChosen()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var path = Path.Combine(_root.FullName, "game.exe");
        File.WriteAllText(path, "");
        store.SaveGame(new Game { Title = "Alpha" });
        store.SaveGame(new Game { Title = "Zulu", ExecutablePath = path });
        var vm = _services.GetRequiredService<MainViewModel>();
        Assert.Equal("Zulu", vm.Library.First().Title);
        vm.Order = "По названию";
        Assert.Equal("Alpha", vm.Library.First().Title);
    }

    [Fact]
    public void LibraryUsesCaseInsensitiveTitlesWithinInstallationAndStatusGroups()
    {
        var store = _services.GetRequiredService<JournalStore>();
        store.SaveGame(new Game { Title = "HITMAN 2", Status = GameStatus.Completed });
        store.SaveGame(new Game { Title = "Hades", Status = GameStatus.Completed });
        store.SaveGame(new Game { Title = "Zulu", Status = GameStatus.InProgress });
        var vm = _services.GetRequiredService<MainViewModel>();
        Assert.Equal(new[] { "Hades", "HITMAN 2", "Zulu" }, vm.Library.Select(g => g.Title));
        vm.Order = "По статусу";
        Assert.Equal(new[] { "Zulu", "Hades", "HITMAN 2" }, vm.Library.Select(g => g.Title));
        vm.ChangeStatus(vm.Library.Last(), GameCard.Statuses[(int)GameStatus.InProgress]);
        Assert.Equal(new[] { "HITMAN 2", "Zulu", "Hades" }, vm.Library.Select(g => g.Title));
    }

    [Fact]
    public void MultipleStatusesCanBeCombinedWithOtherFiltersAndCleared()
    {
        var store = _services.GetRequiredService<JournalStore>();
        store.SaveGame(new Game { Title = "First", Status = GameStatus.InProgress, Genre = "RPG" });
        store.SaveGame(new Game { Title = "Second", Status = GameStatus.Abandoned, Genre = "RPG" });
        store.SaveGame(new Game { Title = "Third", Status = GameStatus.Completed, Genre = "RPG" });
        store.SaveGame(new Game { Title = "Fourth", Status = GameStatus.InProgress });
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.ToggleStatusCommand.Execute(GameStatus.InProgress);
        vm.ToggleStatusCommand.Execute(GameStatus.Abandoned);
        Assert.Equal(3, vm.Library.Count());
        vm.GenreFilter = "RPG";
        Assert.Equal(new[] { "First", "Second" }, vm.Library.Select(g => g.Title));
        vm.ToggleStatusCommand.Execute(GameStatus.InProgress);
        Assert.Equal("Second", Assert.Single(vm.Library).Title);
        vm.ToggleStatusCommand.Execute(null);
        Assert.Equal(3, vm.Library.Count());
        vm.ToggleStatusCommand.Execute(GameStatus.Completed);
        vm.ClearLibraryFiltersCommand.Execute(null);
        Assert.False(vm.HasLibraryFilters);
        Assert.Equal(4, vm.Library.Count());
    }

    [Fact]
    public void HiddenGameKeepsItsPhotosAndReturnsFromSettings()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Game" };
        store.SaveGame(game);
        store.AddPhoto(game.Id, "first.png");
        store.SetHidden(game.Id, true);
        var vm = _services.GetRequiredService<MainViewModel>();
        Assert.Empty(vm.Albums);
        Assert.Empty(vm.Library);
        vm.SelectedSection = AppSection.Settings;
        vm.HideCommand.Execute(Assert.Single(vm.HiddenGames));
        Assert.Equal(AppSection.Settings, vm.SelectedSection);
        Assert.Single(vm.Library);
        Assert.Single(vm.Albums);
    }

    [Fact]
    public void ReviewProfileUsesOnlyLiveCriteriaAndKeepsMasterpiecesFirst()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var first = new Game { Title = "First", Score = 2 };
        var second = new Game { Title = "Second" };
        var hidden = new Game { Title = "Hidden" };
        store.SaveGame(first);
        store.SaveGame(second);
        store.SaveGame(hidden);
        store.SetHidden(hidden.Id, true);
        store.UpdateScores(first.Id, """{"gameplay":6,"story":11,"sound":0,"bugs":3,"optimization":2,"netcode":3}""");
        store.UpdateScores(second.Id, """{"story":10}""");
        store.UpdateScores(hidden.Id, """{"story":1}""");
        var vm = _services.GetRequiredService<MainViewModel>();
        Assert.Equal(2, vm.ReviewProfile.Count());
        Assert.Equal(8d, vm.Games.Single(g => g.Id == first.Id).ReviewAverage);
        var story = vm.ReviewProfile.Single(m => m.Count == 2);
        Assert.Equal(10, story.Mean);
        vm.Query = "Second";
        story.ShowGames.Execute(null);
        Assert.False(vm.HasLibraryFilters);
        Assert.Equal(first.Id, vm.Library.First().Id);
        Assert.EndsWith("10+", vm.Library.First().SortBadge);
        vm.OpenCommand.Execute(vm.Library.First());
        vm.ReviewRows.ElementAt(1).ToggleNotApplicable.Execute(null);
        Assert.Equal(second.Id, vm.Library.First().Id);
        Assert.Empty(vm.Library.Last().SortBadge);
        Assert.Equal(6d, vm.Library.Last().ReviewAverage);
        vm.Order = vm.Orders[0];
        Assert.All(vm.Games, g => Assert.Empty(g.SortBadge));
        vm.Period = 1;
        Assert.Empty(vm.ReviewProfile);
    }

    [Fact]
    public void LibrarySearchHandlesPunctuationWordOrderAndKeyboardLayout()
    {
        var store = _services.GetRequiredService<JournalStore>();
        store.SaveGame(new Game { Title = "Baldur’s Gate 3" });
        store.SaveGame(new Game { Title = "Half-Life" });
        var vm = _services.GetRequiredService<MainViewModel>();
        foreach (var query in new[] { "3 baldurs", "ифдвгкы", "Half Life", "halflife" })
        {
            vm.Query = query;
            Assert.Single(vm.Library);
            Assert.Contains("1 / 2", vm.LibrarySummary);
        }
        vm.ClearLibraryFiltersCommand.Execute(null);
        Assert.Equal(2, vm.Library.Count());
    }

    [Fact]
    public void GallerySearchSpansAlbumsRespectsHiddenGamesAndResetsBetweenSections()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Outer Wilds" };
        var hidden = new Game { Title = "Hidden" };
        store.SaveGame(game);
        store.SaveGame(hidden);
        store.AddPhoto(hidden.Id, "hidden.mp4");
        store.SetHidden(hidden.Id, true);
        for (int i = 0; i < 7; i++) store.AddPhoto(game.Id, $"moon-{i}.png");
        store.AddPhoto(game.Id, "jump.MP4");
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.SelectedSection = AppSection.Gallery;
        vm.GalleryQuery = "outer";
        vm.ShowAlbumCommand.Execute(Assert.Single(vm.VisibleAlbums));
        Assert.Empty(vm.GalleryQuery);
        Assert.Equal(8, vm.Gallery.Count());
        vm.MediaMode = MediaFilter.Pictures;
        Assert.Equal(7, vm.Gallery.Count());
        vm.GalleryQuery = "moon";
        vm.ShowAlbumCommand.Execute(null);
        Assert.Equal("outer", vm.GalleryQuery);
        vm.MediaMode = MediaFilter.Videos;
        vm.GalleryQuery = "";
        Assert.Equal("jump", Assert.Single(vm.Gallery).Name);
        vm.MediaMode = MediaFilter.Pictures;
        vm.GalleryQuery = "wilds moon3";
        Assert.Equal("moon-3", Assert.Single(vm.Gallery).Name);
        vm.OpenCommand.Execute(vm.Games.Single());
        Assert.Equal(4, vm.DetailPreview.Count());
        Assert.Empty(vm.GalleryQuery);
        vm.OpenGameAlbumCommand.Execute(null);
        Assert.Equal(8, vm.Gallery.Count());
        vm.OpenAlbumGameCommand.Execute(null);
        Assert.Equal(AppSection.Details, vm.SelectedSection);
        Assert.Equal(game.Id, vm.Selected!.Id);
        Assert.True(vm.ShowFolders);
    }

    [Fact]
    public void AlbumCardsCombineCoverAndLatestStillAndRespectFiltersAndSorting()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var art = Path.Combine(_root.FullName, "poster.png");
        File.WriteAllText(art, "");
        var game = new Game { Title = "HITMAN 2", CoverImagePath = art };
        var other = new Game { Title = "Hades" };
        store.SaveGame(game);
        store.SaveGame(other);
        store.AddPhoto(game.Id, "Zulu.png");
        store.AddPhoto(game.Id, "alpha.MP4");
        store.AddPhoto(other.Id, "shot.png");
        store.CreateAlbum("Empty");
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.FolderFilter = AlbumFilter.Empty;
        Assert.Equal("Empty", Assert.Single(vm.VisibleAlbums).Label);
        vm.FolderFilter = AlbumFilter.Videos;
        var hitman = Assert.Single(vm.VisibleAlbums);
        Assert.Equal(art, hitman.Cover);
        Assert.Equal("Zulu.png", hitman.Scene);
        Assert.Equal(1, hitman.PictureCount);
        Assert.Equal(1, hitman.VideoCount);
        vm.FolderFilter = AlbumFilter.Pictures;
        vm.AlbumOrder = GallerySort.Title;
        Assert.Equal(new[] { "Hades", "HITMAN 2" }, vm.VisibleAlbums.Select(a => a.Label));
        vm.AlbumOrder = GallerySort.Count;
        Assert.Same(hitman, vm.VisibleAlbums.First());
        vm.FavoriteAlbumCommand.Execute(hitman);
        vm.FolderFilter = AlbumFilter.Favorites;
        vm.ShowAlbumCommand.Execute(Assert.Single(vm.VisibleAlbums));
        vm.FileOrder = GallerySort.Title;
        Assert.Equal(new[] { "alpha", "Zulu" }, vm.Gallery.Select(p => p.Name));
        vm.ShowAlbumCommand.Execute(null);
        vm.FavoriteAlbumCommand.Execute(hitman);
        Assert.Empty(vm.VisibleAlbums);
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
        vm.Album = Assert.Single(vm.Albums).Owner.Id;
        Assert.Equal(2, vm.Gallery.Count());
        var photo = vm.Gallery.Last();
        var originalGames = vm.Games;
        var folder = Assert.Single(vm.Albums);
        vm.FavoritePhotoCommand.Execute(photo);
        vm.FavoriteAlbumCommand.Execute(folder);
        Assert.True(photo.IsFavorite);
        Assert.True(folder.IsFavorite);
        Assert.Same(originalGames, vm.Games);
        Assert.Same(photo, vm.Photos.Single(p => p.Image.Id == photo.Image.Id));
        vm.FavoritesFirst = true;
        Assert.True(vm.Gallery.First().Image.IsFavorite);
        Assert.Equal(2, vm.Gallery.Count());
        Assert.Single(store.Read().Single().Screenshots, p => p.IsFavorite);
    }

    [Fact]
    public void FolderFavoritesAreIndependentOfGamesAndPhotos()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var app = new Game { Title = "Telegram Desktop", ExecutablePath = "telegram.exe", Hidden = true };
        store.SaveGame(app);
        store.AddPhoto(app.Id, "first.png");
        var folder = store.CreateAlbum("Путешествия");
        var vm = _services.GetRequiredService<MainViewModel>();
        Assert.Equal("Telegram Desktop", vm.Albums.First().Label);
        vm.FavoriteAlbumCommand.Execute(vm.Albums.Single(a => a.Owner.Id == folder));
        vm.FavoritesFirst = true;
        Assert.Equal(folder, vm.Albums.First().Owner.Id);
        vm.FavoriteAlbumCommand.Execute(vm.Albums.Last());
        vm.Reload();
        Assert.Equal(2, vm.Albums.Count(a => a.IsFavorite));
        Assert.False(store.Read().Single().IsFavorite);
        Assert.False(vm.Photos.Single().IsFavorite);
        Assert.True(Preferences.Load(new ConfigurationBuilder().Build(), _root.FullName).FavoritesFirst);
    }

    [Fact]
    public void BackRestoresTheOriginalShelfAndSavesNotes()
    {
        var store = _services.GetRequiredService<JournalStore>();
        store.SaveGame(new Game { Title = "Control", Genre = "Экшен" });
        var vm = _services.GetRequiredService<MainViewModel>();
        var card = vm.Games.Single();
        vm.HomeStatus = card.Status;
        vm.OpenCommand.Execute(card);
        vm.Note = "The maze";
        vm.OpenCommand.Execute(card);
        Assert.True(vm.GoBack());
        Assert.Equal(AppSection.Home, vm.SelectedSection);
        Assert.Same(card, Assert.Single(vm.StatusGames));
        Assert.Equal("The maze", store.Read().Single().Review);
        Assert.False(vm.GoBack());
        vm.OpenCommand.Execute(card);
        vm.FindGenreCommand.Execute(card.GenreTags.First());
        Assert.Equal(AppSection.Library, vm.SelectedSection);
        Assert.Equal(card.GenreTags.First(), vm.GenreFilter);
        Assert.Same(card, Assert.Single(vm.Library));
        vm.OpenCommand.Execute(card);
        vm.GoBack();
        Assert.Equal(AppSection.Library, vm.SelectedSection);
        Assert.True(vm.HasLibraryFilters);
    }

    [Fact]
    public void BackRestoresAlbumAndSearchThenReturnsToFolderResults()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Control" };
        store.SaveGame(game);
        store.AddPhoto(game.Id, "Maze.png");
        store.AddPhoto(game.Id, "Office.png");
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.SelectedSection = AppSection.Gallery;
        vm.GalleryQuery = "contro";
        vm.ShowAlbumCommand.Execute(vm.VisibleAlbums.Single());
        vm.MediaMode = MediaFilter.Pictures;
        vm.GalleryQuery = "maze";
        vm.OpenAlbumGameCommand.Execute(null);
        vm.ReturnFromDetailsCommand.Execute(null);
        Assert.Equal(AppSection.Gallery, vm.SelectedSection);
        Assert.Equal(game.Id, vm.Album);
        Assert.Equal(MediaFilter.Pictures, vm.MediaMode);
        Assert.Equal("Maze", Assert.Single(vm.Gallery).Name);
        vm.GoBack();
        Assert.True(vm.ShowFolders);
        Assert.Equal("contro", vm.GalleryQuery);
    }

    [Fact]
    public void ChangingStatusUpdatesTheShelfAndFiltersInPlace()
    {
        var store = _services.GetRequiredService<JournalStore>();
        store.SaveGame(new Game { Title = "Control" });
        var vm = _services.GetRequiredService<MainViewModel>();
        var card = vm.Games.Single();
        vm.ToggleStatusCommand.Execute(card.Data.Status);
        vm.ChangeStatus(card, GameCard.Statuses[1]);
        Assert.Empty(vm.Library);
        Assert.Same(card, vm.StatusGames.Single());
        Assert.Equal(card.Data.Status, store.Read().Single().Status);
        vm.ChangeStatus(card, GameCard.Statuses[2]);
        Assert.Equal(1, vm.Completed);
        Assert.Empty(vm.StatusGames);
        Assert.Same(card, vm.Games.Single());
    }

    [Fact]
    public void HomeStartsInProgressAndKeepsSelectedStatus()
    {
        var store = _services.GetRequiredService<JournalStore>();
        store.SaveGame(new Game { Title = "Control", ExecutablePath = "control.exe" });
        var vm = _services.GetRequiredService<MainViewModel>();
        Assert.Equal("Прохожу", vm.HomeStatus);
        vm.Filter = "♥ Избранное";
        var category = vm.Categories.Single(c => c.Label == vm.Games.Single().Status);
        vm.BrowseCategoryCommand.Execute(category);
        Assert.Equal("Control", Assert.Single(vm.StatusGames).Title);
        Assert.Equal(AppSection.Home, vm.SelectedSection);
        Assert.Equal("♥ Избранное", vm.Filter);
        vm.BrowseCategoryCommand.Execute(category);
        Assert.Equal(category.Label, vm.HomeStatus);
    }

    [Fact]
    public void OnlyMigrateLegacyDefaultOnce()
    {
        var config = new ConfigurationBuilder().Build();
        File.WriteAllText(Path.Combine(_root.FullName, "preferences.json"), """{"Shortcut":{"VirtualKey":145}}""");
        var settings = Preferences.Load(config, _root.FullName);
        Assert.Equal("F8", settings.Shortcut.ToString());
        settings.Shortcut = new CaptureShortcut(0x91);
        settings.Save(_root.FullName);
        Assert.Equal(settings.Shortcut, Preferences.Load(config, _root.FullName).Shortcut);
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
        vm.CreateList(new TierList { Name = $"List {vm.Lists.Count + 1}" });
        vm.Picked = vm.Games.Single();
        vm.AssignCommand.Execute("S");
        Assert.Single(vm.Rows.First().Cards);
        vm.CreateList(new TierList { Name = $"List {vm.Lists.Count + 1}" });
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
    public void OverlayFollowsFocusAndRemembersManualChoiceOnlyForThisSession()
    {
        var hud = new OverlaySession();
        var game = Guid.NewGuid();
        var next = Guid.NewGuid();
        Assert.False(hud.Update(game, null, true, false, 1));
        hud.Toggle(100);
        Assert.True(hud.Update(game, game, true, false, 101));
        Assert.False(hud.Compact(true, 7099));
        Assert.True(hud.Compact(true, 7100));
        Assert.False(hud.Compact(false, 7100));
        Assert.False(hud.Update(null, game, true, false, 7200));
        Assert.True(hud.Update(game, game, true, false, 7300));
        Assert.False(hud.Update(next, game, true, false, 7400));
        hud.Toggle(7500);
        Assert.True(hud.Update(next, next, true, false, 7501));
        Assert.False(hud.Update(null, null, true, false, 7600));
        Assert.False(hud.Update(next, next, true, false, 7700));
    }

    [Fact]
    public void AutomaticOverlayWaitsForFocusAndRespectsDismissal()
    {
        var hud = new OverlaySession();
        var game = Guid.NewGuid();
        Assert.False(hud.Update(null, game, true, true, 1));
        Assert.True(hud.Update(game, game, true, true, 10000));
        Assert.False(hud.Compact(true, 10001));
        hud.Toggle(10002);
        Assert.False(hud.Update(null, game, true, true, 10003));
        Assert.False(hud.Update(game, game, true, true, 10004));
        Assert.True(hud.Update(Guid.NewGuid(), game, true, true, 10005));
        Assert.False(hud.Update(game, game, false, true, 10006));
    }

    [Fact]
    public void OverlayOnlyAddsUnsavedTimeAndSplitsSessionsAtLocalMidnight()
    {
        var midnight = DateTime.Today.ToUniversalTime();
        var start = midnight.AddMinutes(-10);
        var game = new Game { TotalPlayTimeSeconds = 3900 };
        game.Sessions.Add(new Session { StartTime = start, EndTime = start.AddMinutes(15), DurationSeconds = 900 });
        game.Sessions.Add(new Session { StartTime = start.AddHours(-2), EndTime = start.AddHours(-2).AddMinutes(50), DurationSeconds = 3000 });
        var card = new GameCard(game);
        Assert.Equal((1200L, 600L, 4200L), OverlaySession.Times(card, start, midnight.AddMinutes(10)));
        Assert.Equal((0L, 300L, 3900L), OverlaySession.Times(card, null, midnight.AddMinutes(10)));
        Assert.Equal((60L, 360L, 3960L), OverlaySession.Times(card, midnight.AddMinutes(9), midnight.AddMinutes(10)));
    }

    [Fact]
    public void OverlaySettingsPreserveExistingShortcutsOnUpgrade()
    {
        var config = new ConfigurationBuilder().Build();
        File.WriteAllText(Path.Combine(_root.FullName, "preferences.json"),
            """{"Capture":true,"Shortcut":{"VirtualKey":121,"Modifiers":2}}""");
        var p = Preferences.Load(config, _root.FullName);
        Assert.True(p.Capture);
        Assert.False(p.Overlay);
        Assert.Equal(CaptureShortcut.OverlayDefault, p.Shortcut);
        p.Overlay = true;
        p.OverlayShortcut = new CaptureShortcut(0x7A);
        p.OverlayCorner = OverlayCorner.BottomLeft;
        p.CompactOverlay = false;
        p.ShowOverlayOnStart = true;
        p.Save(_root.FullName);
        var saved = Preferences.Load(config, _root.FullName);
        Assert.True(saved.Overlay);
        Assert.Equal(p.OverlayShortcut, saved.OverlayShortcut);
        Assert.Equal(OverlayCorner.BottomLeft, saved.OverlayCorner);
        Assert.False(saved.CompactOverlay);
        Assert.True(saved.ShowOverlayOnStart);
    }

    [Fact]
    public void OverlayFitsTheGameEvenOnAMonitorToTheLeft()
    {
        var area = new System.Drawing.Rectangle(-1600, 100, 1200, 800);
        Assert.Equal(new System.Drawing.Point(-768, 708),
            GamerHub.UI.Views.SessionOverlay.Position(area, OverlayCorner.BottomRight, 352, 176, 16));
        Assert.Equal(new System.Drawing.Point(-1584, 116),
            GamerHub.UI.Views.SessionOverlay.Position(area, OverlayCorner.TopLeft, 352, 176, 16));
        Assert.Null(GamerHub.UI.Views.SessionOverlay.Position(area, OverlayCorner.TopLeft, 1300, 176, 16));
    }

    [Fact]
    public void CaptureShortcutSupportsSingleKeyAndCombinations()
    {
        var settings = _services.GetRequiredService<Preferences>();
        Assert.Equal("F8", settings.Shortcut.ToString());
        Assert.True(settings.VideoCapture);
        Assert.Equal("Ctrl + F9", settings.VideoShortcut.ToString());
        settings.VideoShortcut = new CaptureShortcut(0x7A);
        settings.GameAudio = false;
        settings.Shortcut = new CaptureShortcut(0x79, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Alt);
        settings.Save(_root.FullName);
        var loaded = Preferences.Load(new ConfigurationBuilder().Build(), _root.FullName);
        Assert.Equal("Ctrl + Alt + F10", loaded.Shortcut.ToString());
        Assert.Equal("F11", loaded.VideoShortcut.ToString());
        Assert.False(loaded.GameAudio);
    }

    [Fact]
    public void RecordedClipsShareTheGameAlbumAndKeepTheirExtension()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Clips" };
        store.SaveGame(game);
        var folder = store.ImageFolder(game.Id);
        var now = DateTime.Now;
        var path = GameVideo.NewPath(folder, now);
        File.WriteAllText(path, "test");
        Assert.NotEqual(path, GameVideo.NewPath(folder, now));
        var id = store.AddPhoto(game.Id, path);
        var vm = _services.GetRequiredService<MainViewModel>();
        var album = Assert.Single(vm.Albums);
        Assert.Equal(game.Id, album.Owner.Id);
        Assert.True(album.Preview!.IsVideo);
        Assert.NotEqual(path, album.Preview.PreviewPath);
        var name = store.RenamePhoto(id, "Final");
        Assert.Equal(Path.Combine(folder, "Final.mp4"), name);
        store.RenameAlbum(game.Id, "Highlights");
        Assert.True(File.Exists(Path.Combine(store.ImageFolder(game.Id), "Final.mp4")));
        Assert.Equal(0, new YearReview(now.Year, [], vm.Games, vm.Photos).Screenshots);
    }

    [Fact]
    public async Task RemovalIsReversibleAndDoesNotDeleteHistoryOrChangeStatus()
    {
        var path = Path.Combine(_root.FullName, "story.exe");
        File.WriteAllText(path, "unchanged");
        var game = new Game { Title = "Story", ExecutablePath = path, Genre = "RPG", Score = 9 };
        var store = _services.GetRequiredService<JournalStore>();
        store.SaveGame(game);
        var end = DateTime.Today.ToUniversalTime().AddHours(2);
        await _repository.SaveSessionAsync(Guid.NewGuid(), game.Id, end.AddHours(-1), end);
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.ChangeStatus(vm.Games.Single(), "Пройдена");
        vm.ToggleInstallationCommand.Execute(vm.Games.Single());
        vm.Filter = "Удалённые";
        Assert.False(vm.Library.Single().Installed);
        Assert.Equal("unchanged", File.ReadAllText(path));
        Assert.Equal("Пройдена", vm.Library.Single().Status);
        Assert.Single(vm.VisibleHistory);
        Assert.Equal(3600, vm.WeeklyTrend.Last().Seconds);
        Assert.Equal("RPG", vm.FavoriteGenre);
        Assert.Equal(3600, vm.GenreShares.Single().Seconds);
        vm.BrowseCategoryCommand.Execute(vm.Categories.First(c => c.Label == "Пройдена"));
        Assert.Equal(1, vm.Completed);
        Assert.Equal(AppSection.Home, vm.SelectedSection);
        Assert.Single(vm.StatusGames);
        Assert.Equal("Удалённые", vm.Filter);
        vm.ToggleInstallationCommand.Execute(vm.Library.Single());
        vm.Filter = "Все игры";
        Assert.True(vm.Library.Single().Installed);
        Assert.Equal(3600, vm.Leaders.Single().Seconds);
    }

    [Fact]
    public async Task ScanDoesNotRecreateHiddenGames()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var story = new Game { Title = "Example Adventure", Hidden = true };
        store.SaveGame(story);
        var root = _root.CreateSubdirectory("Example Adventure (2024)");
        var bin = root.CreateSubdirectory(@"Example\Binaries\Win64");
        File.WriteAllText(Path.Combine(bin.FullName, "Example-Win64-Shipping.exe"), "");
        var scanner = _services.GetRequiredService<LibraryManagerService>();
        await scanner.ScanAndSyncLibraryAsync(default);
        Assert.True(Assert.Single(store.Read()).Hidden);
        store.SetHidden(story.Id, false);
        await scanner.ScanAndSyncLibraryAsync(default);
        Assert.NotEmpty(Assert.Single(store.Read()).ExecutablePath);
    }

    [Fact]
    public async Task PastGamesCanShareAnEmptyPathAndRelinkAfterInstallation()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var story = new Game { Title = "Example Adventure", Genre = "RPG", Review = "Good",
            Status = Domain.Enums.GameStatus.Completed };
        store.SaveGame(story);
        store.SaveGame(new Game { Title = "Other story", Genre = "RPG", Status = Domain.Enums.GameStatus.Completed });
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.Filter = "Удалённые";
        Assert.Equal(2, vm.Library.Count());
        Assert.Equal(2, vm.Completed);
        var root = _root.CreateSubdirectory("Example Adventure (2024)");
        var bin = root.CreateSubdirectory(@"Example\Binaries\Win64");
        File.WriteAllText(Path.Combine(root.FullName, "Example.exe"), "");
        var path = Path.Combine(bin.FullName, "Example-Win64-Shipping.exe");
        File.WriteAllText(path, "");
        await _services.GetRequiredService<LibraryManagerService>().ScanAndSyncLibraryAsync(default);
        vm.Reload();
        Assert.Equal(2, vm.Games.Length);
        Assert.Single(vm.Library);
        var linked = vm.Games.Single(g => g.Id == story.Id);
        Assert.True(linked.Installed);
        Assert.Equal("Good", linked.Data.Review);
        Assert.Equal(path, linked.Data.ExecutablePath);
        Assert.Equal("Пройдена", linked.Status);
    }

    [Fact]
    public async Task MissingExeAndReturningExeDoNotLoseProgress()
    {
        var path = Path.Combine(_root.FullName, "game.exe");
        var game = new Game { Title = "Story", ExecutablePath = path };
        await _repository.AddAsync(game);
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.Filter = "Удалённые";
        Assert.Equal("Удалена", vm.Library.Single().Installation);
        File.WriteAllText(path, "");
        vm.Reload();
        Assert.Empty(vm.Library);
        var now = DateTime.UtcNow;
        await _repository.SaveSessionAsync(Guid.NewGuid(), game.Id, now, now);
        File.Delete(path);
        vm.Reload();
        Assert.Equal("Прохожу", vm.Library.Single().Status);
        File.WriteAllText(path, "");
        vm.Reload();
        Assert.Empty(vm.Library);
        Assert.True(vm.Games.Single().Installed);
        Assert.Equal("Прохожу", vm.Games.Single().Status);
    }

    [Fact]
    public void BoardSearchSelectionShapeAndCaptionsSurviveRestart()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "A" };
        store.SaveGame(game);
        store.SaveGame(new Game { Title = "B" });
        var model = _services.GetRequiredService<MainViewModel>();
        model.CreateList(new TierList { Name = "Лучшие", LibraryIds = [game.Id], Shape = "1:1", ShowTitles = false });
        Assert.Equal("A", model.Unranked.Single().Title);
        model.MoveCard(model.Unranked.Single(), "S", 0);
        model.CreateList(new TierList { Name = "All" });
        Assert.Equal(2, model.Unranked.Count());
        model.BoardSearch = "ЛУч";
        Assert.Equal("Лучшие", model.Boards.Single().List.Name);
        var list = new TierStore(store.Root).Read().First();
        Assert.False(list.ShowTitles);
        Assert.Equal(76, list.CardHeight);
        Assert.Equal("S", list.Ranks[game.Id]);
        Assert.Equal(game.Id, list.LibraryIds!.Single());
    }

    [Fact]
    public void BackgroundDownloadCannotReplaceExplicitCoverChoice()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Adventure", ExecutablePath = "game.exe", CoverImagePath = "old.png" };
        store.SaveGame(game);
        const string url = "https://cdn2.steamgriddb.com/grid/selected.png";
        store.ChooseCover(game.Id, url);
        store.SetRemoteCover(game.Id, "", "automatic");
        var saved = store.Read().Single();
        Assert.Null(saved.CoverImagePath);
        Assert.Equal(url, saved.CoverUrl);
        Assert.True(SteamGridDbService.IsArtworkUrl(saved.CoverUrl));
        Assert.False(SteamGridDbService.IsArtworkUrl("https://steamgriddb.com.example.org/grid.png"));
    }

    [Fact]
    public void LegacyTierKeysSurviveEditsAndExternalGamesStayOffTheShelf()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Local", ExecutablePath = "local.exe" };
        store.SaveGame(game);
        File.WriteAllText(Path.Combine(store.Root, "tiers.json"), System.Text.Json.JsonSerializer.Serialize(new[]
        {
            new { Id = Guid.NewGuid(), Name = "Favourite", Ranks = new Dictionary<Guid, string> { [game.Id] = "S" } }
        }));
        var file = new TierStore(store.Root);
        var list = file.Read().Single();
        list.Bands[0] = list.Bands[0] with { Name = "Лучшие", Color = "#00DDAA" };
        list.Extras.Add(new ExtraGame(Guid.NewGuid(), "Extra", null));
        file.Save([list]);
        var vm = _services.GetRequiredService<MainViewModel>();
        Assert.Single(vm.Games);
        Assert.Null(vm.ActiveList);
        vm.OpenBoardCommand.Execute(vm.Lists.Single());
        Assert.Equal("Лучшие", vm.Rows.First().Band.Name);
        vm.Picked = vm.Unranked.Single();
        vm.AssignCommand.Execute("S");
        vm.LowerBandCommand.Execute(vm.Rows.First().Band);
        Assert.Equal(2, vm.Rows.ElementAt(1).Cards.Length);
        var roundTrip = file.Read().Single();
        Assert.Equal("#00DDAA", roundTrip.Bands[1].Color);
        var removed = roundTrip.WithoutBand("S");
        Assert.Empty(removed.Ranks);
        Assert.Single(removed.Extras);
        Assert.Equal(5, removed.Bands.Count);
    }

    [Fact]
    public void FolderImportCopiesNestedImagesAndSkipsRepeatsAndBrokenFiles()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Screens", ExecutablePath = "screens.exe" };
        store.SaveGame(game);
        var source = _root.CreateSubdirectory("photos");
        var child = source.CreateSubdirectory("2026");
        var file = Path.Combine(child.FullName, "one.png");
        File.WriteAllBytes(file, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
        File.Copy(file, Path.Combine(source.FullName, "copy.PNG"));
        File.WriteAllText(Path.Combine(child.FullName, "broken.jpg"), "oops");
        File.WriteAllText(Path.Combine(child.FullName, "notes.txt"), "hello");
        var files = JournalStore.FolderImages(source.FullName);
        Assert.Equal(new JournalStore.ImportReport(1, 1, 1), store.ImportImages(game.Id, files, default));
        Assert.Equal(new JournalStore.ImportReport(0, 2, 1), store.ImportImages(game.Id, files, default));
        Assert.True(File.Exists(file));
        var shot = store.Read().Single().Screenshots.Single();
        Assert.Equal(store.ImageFolder(game.Id), Path.GetDirectoryName(shot.FilePath));
        Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(shot.FilePath));
        Assert.Throws<OperationCanceledException>(() => store.ImportImages(game.Id, files, new CancellationToken(true)));
    }

    [Fact]
    public void GenreOnlyFillsMissingValuesForTheSameTitle()
    {
        Assert.Equal("RPG", SteamGenres.Pick(["Action", "RPG"]));
        Assert.Equal("Хоррор", SteamGenres.Pick(["Singleplayer", "Horror", "Action"]));
        Assert.Null(SteamGenres.Pick(["Free to Play", "Singleplayer"]));
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Story", ExecutablePath = "game.exe" };
        store.SaveGame(game);
        Assert.False(store.FillGenre(game.Id, "Other", "Экшен"));
        Assert.True(store.FillGenre(game.Id, "Story", "Экшен"));
        game.Genre = "Квест";
        store.SaveGame(game);
        Assert.False(store.FillGenre(game.Id, "Story", "RPG"));
        Assert.Equal("Квест", store.Read().Single().Genre);
    }

    [Fact]
    public void AlbumSearchRanksExactThenPrefixThenSubstring()
    {
        var items = Enumerable.Range(1, 120).Select(i => new AlbumTarget(Guid.NewGuid(), $"Game {i}"))
            .Prepend(new AlbumTarget(Guid.NewGuid(), "The game 1")).ToArray();
        var matches = UI.Views.TitleSearch.Match(items, "GAME 1").ToArray();
        Assert.True(matches.Length > 4);
        Assert.Equal("Game 1", matches.First().Title);
        Assert.Equal("Game 10", matches[1].Title);
        Assert.Equal("Game 119", UI.Views.TitleSearch.Match(items, "119").Single().Title);
    }

    [Fact]
    public void StandaloneAlbumsAndEmptyGameFoldersSurviveReloadWithoutExtraGames()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "A", ExecutablePath = "game.exe" };
        store.SaveGame(game);
        store.CreateAlbum(game.Title, game.Id);
        var standalone = store.CreateAlbum("Мои снимки");
        Assert.Equal(standalone, store.CreateAlbum(" мои снимки "));
        var vm = _services.GetRequiredService<MainViewModel>();
        Assert.Single(vm.Games);
        Assert.Equal(2, vm.Albums.Count());
        Assert.All(vm.Albums, a => Assert.Equal(0, a.Count));
        var file = Path.Combine(_root.FullName, "photo.png");
        File.WriteAllBytes(file, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
        Assert.Equal(1, store.ImportImages(standalone, [file], default).Added);
        vm.Reload();
        vm.SelectedSection = AppSection.Gallery;
        vm.Album = standalone;
        Assert.Equal("Мои снимки", vm.CurrentAlbum!.Title);
        Assert.Equal(standalone, vm.Gallery.Single().Image.GalleryFolderId);
        Assert.Empty(store.Read().Single().Screenshots);
        vm.FavoritePhotoCommand.Execute(vm.Gallery.Single());
        Assert.True(vm.Gallery.Single().Image.IsFavorite);
        vm.FavoritesFirst = true;
        vm.SelectedSection = AppSection.Library;
        vm.SelectedSection = AppSection.Gallery;
        Assert.Null(vm.Album);
        Assert.True(vm.FavoritesFirst);
        Assert.Equal(2, vm.Albums.Count());
    }

    [Fact]
    public void ImportedTierTilesFollowGamesAcrossRowsAndRestart()
    {
        var vm = _services.GetRequiredService<MainViewModel>();
        var game = new Game { Title = "First", ExecutablePath = "game.exe" };
        _services.GetRequiredService<JournalStore>().SaveGame(game);
        vm.Reload();
        var id = vm.Games.Single().Id;
        var store = new TierStore(_root.FullName);
        var path = Path.Combine(_root.FullName, "sheet.png");
        Exception? error = null;
        var worker = new Thread(() =>
        {
            try
            {
                TierPoster.Save(path, [new TierRow(new TierBand("A", "A", "#FFFFFF"), vm.Games)]);
                var list = new TierList
                {
                    Name = "Imported", LibraryIds = [id],
                    Sheet = new TierSheet { FilePath = path, Tiles = { [id] = new(12, 12, 64, 64) } }
                }.Place(id, "A", [], 0).Place(id, "B", [], 0);
                store.Save([list]);
                vm.ActiveList = store.Read().Single();
                var card = vm.Rows.Single(r => r.Band.Key == "B").Cards.Single();
                Assert.Equal(64, card.BoardTile!.PixelWidth);
                Assert.Null(vm.Games.Single().BoardTile);
                Assert.Null(new TierSheet { FilePath = path, Tiles = { [id] = new(-1, 0, 20, 20) } }.GetTile(id));
                File.Delete(path);
                Assert.Null(store.Read().Single().Sheet!.GetTile(id));
            }
            catch (Exception ex) { error = ex; }
        });
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        worker.Join();
        Assert.Null(error);
    }

    [Fact]
    public void TierPosterWrapsLongRowsAndSavesReadablePng()
    {
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.CreateList(new TierList { Name = $"List {vm.Lists.Count + 1}" });
        var row = vm.Rows.First();
        var cards = Enumerable.Range(1, 25).Select(i => new GameCard(new Game { Title = $"Game {i}", ExecutablePath = $"{i}.exe" })).ToArray();
        var path = Path.Combine(_root.FullName, "tier.png");
        Exception? error = null;
        var worker = new Thread(() =>
        {
            try
            {
                var single = TierPoster.Render([row with { Cards = cards[..12] }]);
                TierPoster.Save(path, [row with { Cards = cards }]);
                using var file = File.OpenRead(path);
                var png = new System.Windows.Media.Imaging.PngBitmapDecoder(file,
                    System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                var exported = Assert.Single(png.Frames);
                Assert.Equal(single.PixelWidth, exported.PixelWidth);
                Assert.True(exported.PixelHeight > 2 * single.PixelHeight);
            }
            catch (Exception ex) { error = ex; }
        });
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        worker.Join();
        Assert.Null(error);
    }

    [Fact]
    public void ReorderingWithinAndBetweenTiersSurvivesReload()
    {
        var store = _services.GetRequiredService<JournalStore>();
        foreach (var name in new[] { "007", "Overcooked", "Control" })
            store.SaveGame(new Game { Title = name, ExecutablePath = name + ".exe" });
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.CreateList(new TierList { Name = $"List {vm.Lists.Count + 1}" });
        var bond = vm.Games.Single(g => g.Title == "007");
        var cook = vm.Games.Single(g => g.Title == "Overcooked");
        var control = vm.Games.Single(g => g.Title == "Control");
        vm.MoveCard(cook, "A", 0);
        vm.MoveCard(bond, "A", 1);
        vm.MoveCard(bond, "A", 0);
        vm.MoveCard(control, "B", 0);
        vm.MoveCard(control, "A", 1);
        vm.Reload();
        Assert.Equal(["007", "Control", "Overcooked"], vm.Rows.ElementAt(1).Cards.Select(g => g.Title));
        vm.MoveCard(control, "A", 3);
        vm.MoveCard(control, "-", 0);
        var saved = new TierStore(store.Root).Read().Single();
        Assert.Equal([bond.Id, cook.Id], saved.Order.Where(id => saved.Ranks.ContainsKey(id)));
        Assert.Equal(control.Id, vm.Unranked.Single().Id);
        Assert.Empty(vm.Rows.ElementAt(2).Cards);
        vm.OpenBoardCommand.Execute(null);
        Assert.Null(vm.ActiveList);
        Assert.Equal([bond.Id, cook.Id], Assert.Single(vm.Boards).Posters.Select(g => g.Id));
    }

    [Fact]
    public void FavoriteDoesNotOverwriteDownloadedGenresAndRandomUsesCurrentFilter()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var story = new Game { Title = "Story", ExecutablePath = "story.exe" };
        store.SaveGame(story);
        store.SaveGame(new Game { Title = "Race", ExecutablePath = "race.exe", Genre = "Гонки" });
        var vm = _services.GetRequiredService<MainViewModel>();
        var stale = vm.Games.Single(game => game.Title == "Story");
        Assert.True(store.FillGenre(story.Id, story.Title, "RPG"));
        var photos = vm.Photos;
        vm.FavoriteCommand.Execute(stale);
        Assert.Same(stale, vm.Games.Single(game => game.Title == "Story"));
        Assert.Same(photos, vm.Photos);
        Assert.Contains("RPG", vm.AvailableGenres);
        Assert.DoesNotContain("Жанр · RPG", vm.Filters);
        vm.Filter = "♥ Избранное";
        vm.GenreFilter = "Гонки";
        Assert.Empty(vm.Library);
        vm.GenreFilter = "RPG";
        Assert.True(vm.Library.Single().IsFavorite);
        vm.RandomGameCommand.Execute(null);
        Assert.Equal(story.Id, vm.Selected!.Id);
    }

    [Fact]
    public void AlbumUpgradeKeepsFilesAndCustomDestinationIsRespected()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var app = new Game { Title = "Telegram Desktop", ExecutablePath = "app.exe" };
        store.SaveGame(app);
        var legacy = Directory.CreateDirectory(Path.Combine(store.ScreenshotsRoot, app.Id.ToString("N")));
        var original = Path.Combine(legacy.FullName, "old.png");
        File.WriteAllText(original, "photo");
        store.AddPhoto(app.Id, original);
        store.UpgradeAlbumNames();
        store.UpgradeAlbumNames();
        var shot = Assert.Single(Assert.Single(store.Read()).Screenshots);
        Assert.Equal("photo", File.ReadAllText(shot.FilePath));
        Assert.Equal("Telegram Desktop", Path.GetFileName(store.ImageFolder(app.Id)));
        var prefs = _services.GetRequiredService<Preferences>();
        prefs.ScreenshotPath = Path.Combine(_root.FullName, "Shots");
        prefs.Save(store.Root);
        Assert.Equal(Path.Combine(prefs.ScreenshotPath, app.Title), store.ImageFolder(app.Id));
        Assert.Equal(prefs.ScreenshotPath, Preferences.Load(new ConfigurationBuilder().Build(), store.Root).ScreenshotPath);
        Assert.True(File.Exists(shot.FilePath));
        var folder = store.CreateAlbum("Telegram Desktop");
        Assert.NotEqual(store.ImageFolder(app.Id), store.ImageFolder(folder));
    }

    [Fact]
    public void ReviewSurvivesNavigationAndDoesNotOverwriteFavorite()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Story", ExecutablePath = "story.exe" };
        store.SaveGame(game);
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.OpenCommand.Execute(vm.Games.Single());
        vm.Note = "Next stop";
        vm.FavoriteCommand.Execute(vm.Selected);
        vm.SelectedSection = AppSection.Library;
        var saved = Assert.Single(store.Read());
        Assert.True(saved.IsFavorite);
        Assert.Equal("Next stop", saved.Review);
    }

    [Fact]
    public async Task PeriodClipsOvernightSessionAndSharesTimeAcrossGenres()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Story", ExecutablePath = "story.exe", Genre = "RPG" };
        store.SaveGame(game);
        store.AppendGenres(game.Id, game.Title, "RPG, Приключения");
        var midnight = DateTime.Today.ToUniversalTime();
        await _repository.SaveSessionAsync(Guid.NewGuid(), game.Id, midnight.AddMinutes(-20), midnight.AddMinutes(10));
        var vm = _services.GetRequiredService<MainViewModel>();
        vm.Period = 1;
        Assert.Equal(600, vm.WeeklyTrend.Sum(item => item.Seconds));
        Assert.Equal(2, vm.GenreShares.Length);
        Assert.Equal(600, vm.GenreShares.Sum(item => item.Seconds));
        vm.GenreFilter = "Приключения";
        Assert.Single(vm.Library);
        for (int i = 2; i < vm.Periods.Length; i++)
        {
            vm.Period = i;
            Assert.Equal(1800, vm.WeeklyTrend.Sum(item => item.Seconds));
            Assert.Equal(1800, vm.PeriodBars.Sum(item => item.Seconds));
        }
    }

    [Fact]
    public void EnglishFiltersAndTierCoverSurviveRefresh()
    {
        var store = _services.GetRequiredService<JournalStore>();
        store.SaveGame(new Game { Title = "Story", ExecutablePath = "story.exe", Genre = "Приключения" });
        var vm = _services.GetRequiredService<MainViewModel>();
        try
        {
            vm.Settings.Language = "en";
            vm.ApplyLanguage();
            vm.Reload();
            vm.GenreFilter = "Adventure";
            vm.ToggleStatusCommand.Execute(vm.StatusChoices.Single(s => s.Label == "Not started").Value);
            Assert.Single(vm.Library);
            Assert.Equal("Home", vm.Title);
            var file = new TierStore(store.Root);
            file.Save([new TierList { CoverPath = "poster.png" }]);
            Assert.Equal("poster.png", file.Read().Single().CoverPath);
        }
        finally { GamerHub.UI.Locale.Apply("ru"); }
    }

    [Fact]
    public void AlbumAndPhotoRenameKeepFilesFavoritesAndGameIdentity()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Outer Wilds", ExecutablePath = "game.exe" };
        store.SaveGame(game);
        var original = Path.Combine(store.ImageFolder(game.Id), "Old.png");
        File.WriteAllText(original, "picture");
        var id = store.AddPhoto(game.Id, original);
        store.TogglePhoto(id);
        Assert.Throws<ArgumentException>(() => store.RenamePhoto(id, "../bad"));
        var second = Path.Combine(store.ImageFolder(game.Id), "Taken.png");
        File.WriteAllText(second, "other");
        store.AddPhoto(game.Id, second);
        Assert.Throws<IOException>(() => store.RenamePhoto(id, "Taken"));
        Assert.Equal(Path.Combine(store.ImageFolder(game.Id), "First flight.png"), store.RenamePhoto(id, "First flight.png"));
        store.RenameAlbum(game.Id, "Space");
        var saved = Assert.Single(store.Read());
        Assert.Equal("Outer Wilds", saved.Title);
        Assert.Equal("Space", saved.AlbumName);
        var shot = saved.Screenshots.Single(s => s.Id == id);
        Assert.True(shot.IsFavorite);
        Assert.Equal(Path.Combine(store.ScreenshotsRoot, "Space", "First flight.png"), shot.FilePath);
        Assert.Equal("picture", File.ReadAllText(shot.FilePath));
        Assert.Equal("other", File.ReadAllText(saved.Screenshots.Single(s => s.Id != id).FilePath));
        var album = store.CreateAlbum("Screenshots");
        store.RenameAlbum(album, "Highlights");
        Assert.Equal("Highlights", Assert.Single(store.ReadFolders()).Name);
    }

    [Fact]
    public void GenreLookupRespectsManualChangesAndAddsMultipleTags()
    {
        var store = _services.GetRequiredService<JournalStore>();
        var game = new Game { Title = "Story", ExecutablePath = "story.exe" };
        store.SaveGame(game);
        var tags = SteamGenres.PickMany(["Horror", "Action", "FPS", "Shooter"]);
        Assert.True(store.ResolveGenres(game.Id, game.Title, null, tags!));
        Assert.Equal(3, SteamGenres.Split(store.Read().Single().Genre).Length);
        game.Genre = "Мой жанр";
        store.SaveGame(game);
        Assert.False(store.ResolveGenres(game.Id, game.Title, game.Genre, tags!));
        Assert.Equal("Мой жанр", store.Read().Single().Genre);
    }

    [Fact]
    public void RichNotesRoundTripUnicodeAndBold()
    {
        Exception? failure = null;
        var worker = new Thread(() =>
        {
            try
            {
                var document = new System.Windows.Documents.FlowDocument();
                const string text = "Заметка 😄";
                UI.Views.Details.DetailsView.LoadNote(document, text);
                var range = new System.Windows.Documents.TextRange(document.ContentStart, document.ContentEnd);
                range.ApplyPropertyValue(System.Windows.Documents.TextElement.FontWeightProperty, System.Windows.FontWeights.Bold);
                var encoded = UI.Views.Details.DetailsView.SerializeNote(document);
                var restored = new System.Windows.Documents.FlowDocument();
                UI.Views.Details.DetailsView.LoadNote(restored, encoded);
                var copy = new System.Windows.Documents.TextRange(restored.ContentStart, restored.ContentEnd);
                Assert.Equal(text, copy.Text.Trim());
                Assert.Equal(System.Windows.FontWeights.Bold, copy.GetPropertyValue(System.Windows.Documents.TextElement.FontWeightProperty));
            }
            catch (Exception ex) { failure = ex; }
        });
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        worker.Join();
        Assert.Null(failure);
    }
    public void Dispose()
    {
        _services.Dispose();
        _root.Delete(true);
    }
}
