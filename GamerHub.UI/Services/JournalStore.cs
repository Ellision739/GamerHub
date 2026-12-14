using GamerHub.Domain.Entities;
using GamerHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace GamerHub.UI.Services;

public sealed partial class JournalStore(IDbContextFactory<AppDbContext> factory, string root)
{
    public string Root => root;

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

    public bool FillGenre(Guid id, string title, string genre)
    {
        using var db = factory.CreateDbContext();
        return db.Games.Where(g => g.Id == id && g.Title == title && !g.Hidden && (g.Genre == null || g.Genre.Trim() == ""))
            .ExecuteUpdate(s => s.SetProperty(g => g.Genre, genre)) == 1;
    }

    public void SetFavorite(Guid id, bool favorite)
    {
        using var db = factory.CreateDbContext();
        db.Games.Where(g => g.Id == id).ExecuteUpdate(s => s.SetProperty(g => g.IsFavorite, favorite));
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
        if (db.Games.Any(g => g.Id != input.Id && g.ExecutablePath == input.ExecutablePath))
            throw new InvalidOperationException("Этот EXE уже есть в библиотеке. Проверьте также скрытые игры.");
        if (game == null)
        {
            game = new Game { Id = input.Id };
            db.Games.Add(game);
        }
        // Never overwrite session totals from a stale editor.
        game.Title = input.Title.Trim();
        game.MarkedRemoved = input.MarkedRemoved;
        game.Genre = input.Genre?.Trim();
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

    public void TogglePhoto(Guid id)
    {
        using var db = factory.CreateDbContext();
        var shot = db.Screenshots.Single(s => s.Id == id);
        shot.IsFavorite = !shot.IsFavorite;
        db.SaveChanges();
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
            ImageFolder(game.Id);
            return game.Id;
        }
        name = name.Trim();
        if (name.Length == 0) throw new InvalidOperationException("Введите название папки.");
        var existing = db.GalleryFolders.AsEnumerable().FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (existing != null) return existing.Id;
        var folder = new GalleryFolder { Name = name };
        db.GalleryFolders.Add(folder);
        db.SaveChanges();
        ImageFolder(folder.Id);
        return folder.Id;
    }

    public string ImageFolder(Guid game)
    {
        var parent = Path.Combine(root, "Screenshots");
        using var db = factory.CreateDbContext();
        var existing = db.Screenshots.Where(s => s.GameId == game || s.GalleryFolderId == game).Select(s => s.FilePath).FirstOrDefault();
        var path = Path.GetDirectoryName(existing);
        if (path == null || !string.Equals(Path.GetDirectoryName(path), parent, StringComparison.OrdinalIgnoreCase))
        {
            var title = db.Games.Where(g => g.Id == game).Select(g => g.Title).SingleOrDefault()
                ?? db.GalleryFolders.Single(f => f.Id == game).Name;
            var safe = string.Join("_", title.Split(Path.GetInvalidFileNameChars())).Trim();
            path = Path.Combine(parent, $"{safe[..Math.Min(safe.Length, 72)]} [{game.ToString("N")[..8]}]");
        }
        Directory.CreateDirectory(path);
        return path;
    }

    public void AddPhoto(Guid game, string path)
    {
        using var db = factory.CreateDbContext();
        db.Screenshots.Add(new Screenshot { GameId = game, FilePath = path });
        db.SaveChanges();
    }
}
