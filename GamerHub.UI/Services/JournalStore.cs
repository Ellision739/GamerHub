using GamerHub.Domain.Entities;
using GamerHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace GamerHub.UI.Services;

public sealed class JournalStore(IDbContextFactory<AppDbContext> factory, string root)
{
    public string Root => root;

    public Game[] Read()
    {
        using var db = factory.CreateDbContext();
        return db.Games.AsNoTracking().Include(g => g.Sessions).Include(g => g.Screenshots)
            .AsSplitQuery().OrderByDescending(g => g.LastPlayedAt).ThenBy(g => g.Title).ToArray();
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

    public void TogglePhoto(Guid id)
    {
        using var db = factory.CreateDbContext();
        var shot = db.Screenshots.Single(s => s.Id == id);
        shot.IsFavorite = !shot.IsFavorite;
        db.SaveChanges();
    }

    public string ImageFolder(Guid game)
    {
        var path = Path.Combine(root, "Screenshots", game.ToString("N"));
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
