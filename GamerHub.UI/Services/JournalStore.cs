using GamerHub.Domain.Entities;
using GamerHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace GamerHub.UI.Services;

public sealed partial class JournalStore(IDbContextFactory<AppDbContext> factory, string root, Preferences? preferences = null)
{
    public string Root => root;

    public string ScreenshotsRoot => string.IsNullOrWhiteSpace(preferences?.ScreenshotPath)
        ? Path.Combine(root, "Screenshots") : Path.TrimEndingDirectorySeparator(preferences.ScreenshotPath);

    public void UpdateReview(Guid id, string review)
    {
        using var db = factory.CreateDbContext();
        db.Games.Where(g => g.Id == id).ExecuteUpdate(s => s.SetProperty(g => g.Review, review));
    }

    public void UpdateScores(Guid id, string scores)
    {
        using var db = factory.CreateDbContext();
        db.Games.Where(g => g.Id == id).ExecuteUpdate(s => s.SetProperty(g => g.ReviewScores, scores));
    }

    public HashSet<string> ExcludedPaths()
    {
        using var db = factory.CreateDbContext();
        return db.ExcludedExecutables.Select(e => e.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public void DeleteGame(Guid id)
    {
        using var db = factory.CreateDbContext();
        using var transaction = db.Database.BeginTransaction();
        var game = db.Games.AsNoTracking().Single(g => g.Id == id);
        if (game.ExecutablePath.Length > 0)
        {
            var path = GameDiscovery.Key(game.ExecutablePath);
            if (!db.ExcludedExecutables.Any(e => e.Path == path))
                db.ExcludedExecutables.Add(new ExcludedExecutable { Path = path });
        }
        if (db.Screenshots.Any(s => s.GameId == id))
        {
            var folder = new GalleryFolder { Name = game.AlbumName ?? game.Title, IsFavorite = game.AlbumFavorite };
            db.GalleryFolders.Add(folder);
            db.SaveChanges();
            db.Screenshots.Where(s => s.GameId == id).ExecuteUpdate(s => s
                .SetProperty(x => x.GameId, (Guid?)null).SetProperty(x => x.GalleryFolderId, folder.Id));
        }
        db.SaveChanges();
        db.Games.Where(g => g.Id == id).ExecuteDelete();
        transaction.Commit();
        lock (_folders) _folders.Remove(id);
    }

    public Game[] Read()
    {
        using var db = factory.CreateDbContext();
        return db.Games.AsNoTracking().Include(g => g.Sessions).Include(g => g.Screenshots)
            .AsSplitQuery().OrderByDescending(g => g.LastPlayedAt).ThenBy(g => g.Title).ToArray();
    }

    public void SetRemoteCover(Guid id, string previousUrl, string url)
    {
        using var db = factory.CreateDbContext();
        db.Games.Where(g => g.Id == id && !g.Hidden && g.CoverUrl == previousUrl).ExecuteUpdate(s => s.SetProperty(g => g.CoverUrl, url));
    }

    public void AppendGenres(Guid id, string title, string tags)
    {
        using var db = factory.CreateDbContext();
        var game = db.Games.AsTracking().Single(g => g.Id == id && g.Title == title);
        game.Genre = string.Join(", ", SteamGenres.Split(game.Genre + ", " + tags));
        game.GenresResolved = true;
        db.SaveChanges();
    }

    public bool ResolveGenres(Guid id, string title, string? original, string tags)
    {
        using var db = factory.CreateDbContext();
        var result = string.Join(", ", SteamGenres.Split(original + ", " + tags));
        return db.Games.Where(g => g.Id == id && g.Title == title && !g.Hidden && !g.GenresResolved && g.Genre == original)
            .ExecuteUpdate(s => s.SetProperty(g => g.Genre, result).SetProperty(g => g.GenresResolved, true)) == 1;
    }

    public bool FillGenre(Guid id, string title, string genre)
    {
        using var db = factory.CreateDbContext();
        return db.Games.Where(g => g.Id == id && g.Title == title && !g.Hidden && (g.Genre == null || g.Genre.Trim() == ""))
            .ExecuteUpdate(s => s.SetProperty(g => g.Genre, genre).SetProperty(g => g.GenresResolved, true)) == 1;
    }

    public void SetHidden(Guid id, bool hidden)
    {
        using var db = factory.CreateDbContext();
        db.Games.Where(g => g.Id == id).ExecuteUpdate(s => s.SetProperty(g => g.Hidden, hidden));
    }

    public string? SetFavorite(Guid id, bool favorite)
    {
        using var db = factory.CreateDbContext();
        db.Games.Where(g => g.Id == id).ExecuteUpdate(s => s.SetProperty(g => g.IsFavorite, favorite));
        return db.Games.Where(g => g.Id == id).Select(g => g.Genre).Single();
    }

    public bool LinkInstallation(Guid id, string previous, string path, string? launcher)
    {
        using var db = factory.CreateDbContext();
        return db.Games.Where(g => g.Id == id && !g.Hidden && g.ExecutablePath == previous)
            .ExecuteUpdate(s => s.SetProperty(g => g.ExecutablePath, path)
                .SetProperty(g => g.ExecutableName, Path.GetFileNameWithoutExtension(path))
                .SetProperty(g => g.LaunchPath, launcher)
                .SetProperty(g => g.MarkedRemoved, false)) == 1;
    }

    public void MarkRemoved(Guid id, bool removed)
    {
        using var db = factory.CreateDbContext();
        db.Games.Where(g => g.Id == id).ExecuteUpdate(s => s.SetProperty(g => g.MarkedRemoved, removed));
    }

    public void ChangeStatus(Guid id, Domain.Enums.GameStatus status)
    {
        using var db = factory.CreateDbContext();
        db.Games.Where(g => g.Id == id).ExecuteUpdate(s => s.SetProperty(g => g.Status, status));
    }

    public void ChooseCover(Guid id, string url)
    {
        using var db = factory.CreateDbContext();
        db.Games.Where(g => g.Id == id).ExecuteUpdate(s => s
            .SetProperty(g => g.CoverUrl, url)
            .SetProperty(g => g.CoverImagePath, (string?)null));
    }

    public void SaveGame(Game input)
    {
        using var db = factory.CreateDbContext();
        var game = db.Games.Find(input.Id);
        if (input.ExecutablePath.Length == 0 && db.Games.Any(g => g.Id != input.Id && g.Title == input.Title.Trim() && !g.Hidden))
            throw new InvalidOperationException(T("Эта игра уже есть в библиотеке.", "This game is already in your library."));
        if (input.ExecutablePath.Length != 0 && db.Games.Any(g => g.Id != input.Id && g.ExecutablePath == input.ExecutablePath))
            throw new InvalidOperationException(T("Этот EXE уже есть в библиотеке. Проверьте также скрытые игры.", "This executable is already in your library. Check hidden games too."));
        if (game == null)
        {
            game = new Game { Id = input.Id };
            db.Games.Add(game);
        }
        // Never overwrite session totals from a stale editor.
        if (input.ExecutablePath.Length > 0 &&
            db.ExcludedExecutables.Find(GameDiscovery.Key(input.ExecutablePath)) is { } excluded)
            db.ExcludedExecutables.Remove(excluded);
        game.Title = input.Title.Trim();
        game.MarkedRemoved = input.MarkedRemoved && input.ExecutablePath.Length > 0;
        var genre = input.Genre?.Trim();
        if (db.Entry(game).State == EntityState.Added && SteamGenres.ExplicitTitle(game.Title))
            genre = string.Join(", ", SteamGenres.Split(SteamGenres.Adult + ", " + genre));
        if (game.Genre != genre || string.IsNullOrWhiteSpace(genre))
            game.GenresResolved = !string.IsNullOrWhiteSpace(input.Genre);
        game.Genre = genre;
        game.ExecutablePath = input.ExecutablePath;
        game.ExecutableName = Path.GetFileNameWithoutExtension(input.ExecutablePath);
        game.LaunchPath = input.LaunchPath;
        game.CoverImagePath = input.CoverImagePath;
        game.Collection = input.Collection?.Trim();
        game.Score = input.Score;
        game.Review = input.Review;
        game.IsFavorite = input.IsFavorite;
        game.Status = input.Status;
        game.Hidden = input.Hidden;
        db.SaveChanges();
    }

    public void RateSession(Guid id, byte? rating, string comment)
    {
        using var db = factory.CreateDbContext();
        var session = db.Sessions.Single(s => s.Id == id);
        session.Rating = rating;
        session.Comment = comment.Trim();
        db.SaveChanges();
    }

    public void SetAlbumFavorite(Guid id, bool standalone, bool favorite)
    {
        using var db = factory.CreateDbContext();
        if (standalone)
            db.GalleryFolders.Where(f => f.Id == id).ExecuteUpdate(s => s.SetProperty(f => f.IsFavorite, favorite));
        else
            db.Games.Where(g => g.Id == id).ExecuteUpdate(s => s.SetProperty(g => g.AlbumFavorite, favorite));
    }

    public bool TogglePhoto(Guid id)
    {
        using var db = factory.CreateDbContext();
        var shot = db.Screenshots.Single(s => s.Id == id);
        shot.IsFavorite = !shot.IsFavorite;
        db.SaveChanges();
        return shot.IsFavorite;
    }

    public GalleryFolder[] ReadFolders()
    {
        using var db = factory.CreateDbContext();
        return db.GalleryFolders.AsNoTracking().Include(f => f.Screenshots).ToArray();
    }

    public Guid CreateAlbum(string name, Guid? gameId = null)
    {
        using var db = factory.CreateDbContext();
        if (gameId.HasValue)
        {
            var game = db.Games.Single(g => g.Id == gameId);
            game.HasAlbum = true;
            db.SaveChanges();
            return game.Id;
        }
        name = name.Trim();
        if (name.Length == 0) throw new InvalidOperationException(T("Введите название папки.", "Enter a folder name."));
        var existing = db.GalleryFolders.AsEnumerable().FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (existing != null) return existing.Id;
        var folder = new GalleryFolder { Name = name };
        db.GalleryFolders.Add(folder);
        db.SaveChanges();
        return folder.Id;
    }

    private static string SafeName(string title)
    {
        var name = string.Join("_", title.Split(Path.GetInvalidFileNameChars())).Trim();
        name = name[..Math.Min(name.Length, 80)].TrimEnd(' ', '.');
        if (name.Length == 0) return "Game";
        return System.Text.RegularExpressions.Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "_" + name : name;
    }

    private readonly Dictionary<Guid, string> _folders = [];
    public string ImageFolder(Guid game)
    {
        lock (_folders)
        {
            var parent = ScreenshotsRoot;
            bool IsCurrent(string? path) => path != null && string.Equals(Path.GetDirectoryName(path), parent, StringComparison.OrdinalIgnoreCase);
            using var db = factory.CreateDbContext();
            if (!_folders.TryGetValue(game, out var path) || !IsCurrent(path))
            {
                path = db.Screenshots.Where(s => s.GameId == game || s.GalleryFolderId == game)
                    .Select(s => s.FilePath).AsEnumerable().Select(f => Path.GetDirectoryName(f)).FirstOrDefault(IsCurrent);
                if (path == null)
                {
                    var title = db.Games.Where(g => g.Id == game).Select(g => g.AlbumName ?? g.Title).SingleOrDefault()
                        ?? db.GalleryFolders.Single(f => f.Id == game).Name;
                    var safe = SafeName(title);
                    path = Path.Combine(parent, safe);
                    for (int i = 2; Directory.Exists(path) || File.Exists(path); i++)
                        path = Path.Combine(parent, $"{safe} ({i})");
                }
            }
            Directory.CreateDirectory(path);
            return _folders[game] = path;
        }
    }

    public void UpgradeAlbumNames()
    {
        var parent = Path.Combine(root, "Screenshots");
        if (!Directory.Exists(parent)) return;
        using var db = factory.CreateDbContext();
        var titles = db.Games.ToDictionary(g => g.Id, g => g.AlbumName ?? g.Title);
        foreach (var folder in db.GalleryFolders) titles[folder.Id] = folder.Name;
        foreach (var group in db.Screenshots.AsTracking().ToArray().GroupBy(s => Path.GetDirectoryName(s.FilePath)))
        {
            var old = group.Key;
            var id = group.First().GalleryFolderId ?? group.First().GameId;
            if (old == null || id == null || !titles.TryGetValue(id.Value, out var title)
                || !string.Equals(Path.GetDirectoryName(old), parent, StringComparison.OrdinalIgnoreCase)
                || !Directory.Exists(old)) continue;
            var leaf = Path.GetFileName(old);
            if (leaf != id.Value.ToString("N") && !leaf.EndsWith($"[{id.Value.ToString("N")[..8]}]")) continue;
            var next = Path.Combine(parent, SafeName(title));
            if (Directory.Exists(next) || File.Exists(next)) continue;
            try
            {
                if (File.GetAttributes(old).HasFlag(FileAttributes.ReparsePoint)) continue;
                Directory.Move(old, next);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            try
            {
                foreach (var shot in group) shot.FilePath = Path.Combine(next, Path.GetFileName(shot.FilePath));
                db.SaveChanges();
            }
            catch { Directory.Move(next, old); throw; }
        }
    }

    public Guid AddPhoto(Guid game, string path)
    {
        using var db = factory.CreateDbContext();
        var shot = new Screenshot { GameId = game, FilePath = path };
        db.Screenshots.Add(shot);
        db.SaveChanges();
        return shot.Id;
    }
}
