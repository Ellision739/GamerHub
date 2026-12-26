using GamerHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Services;

public sealed partial class JournalStore
{
    public record ImportReport(int Added, int Duplicates, int Skipped);

    public ImportReport ImportImages(Guid gameId, IEnumerable<string> sources, CancellationToken token)
    {
        using var db = factory.CreateDbContext();
        var destination = ImageFolder(gameId);
        var standalone = db.GalleryFolders.Any(f => f.Id == gameId);
        var hashes = new HashSet<string>();
        // Finish enumeration before copying in case the source contains our destination.
        var candidates = new List<string>();
        token.ThrowIfCancellationRequested();
        foreach (var file in sources)
        {
            token.ThrowIfCancellationRequested();
            candidates.Add(file);
        }
        int duplicates = 0, skipped = 0, added = 0;
        foreach (var path in db.Screenshots.Where(s => s.GameId == gameId || s.GalleryFolderId == gameId).Select(s => s.FilePath))
        {
            token.ThrowIfCancellationRequested();
            // Imported screenshots cannot duplicate a recording. Avoid reading multi-GB clips.
            if (path.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                using var input = File.OpenRead(path);
                hashes.Add(Convert.ToHexString(SHA256.HashData(input)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        foreach (var source in candidates)
        {
            token.ThrowIfCancellationRequested();
            string? target = null;
            DateTime created;
            try
            {
                using var input = File.OpenRead(source);
                var hash = Convert.ToHexString(SHA256.HashData(input));
                if (hashes.Contains(hash)) { duplicates++; continue; }
                created = File.GetLastWriteTimeUtc(source);
                input.Position = 0;
                var preview = new BitmapImage();
                preview.BeginInit();
                preview.DecodePixelWidth = 128;
                preview.CacheOption = BitmapCacheOption.OnLoad;
                preview.StreamSource = input;
                preview.EndInit();
                var name = SafeName(Path.GetFileNameWithoutExtension(source));
                var ext = Path.GetExtension(source);
                var copy = Path.Combine(destination, name + ext);
                for (int i = 2; File.Exists(copy) || Directory.Exists(copy); i++)
                    copy = Path.Combine(destination, $"{name} ({i}){ext}");
                input.Position = 0;
                using var output = new FileStream(copy, FileMode.CreateNew);
                target = copy;
                input.CopyTo(output);
                hashes.Add(hash);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                or FormatException or ArgumentException or InvalidOperationException)
            {
                if (target != null) File.Delete(target);
                skipped++;
                continue;
            }
            db.Screenshots.Add(new Screenshot
            {
                GameId = standalone ? null : gameId, GalleryFolderId = standalone ? gameId : null,
                FilePath = target, CreatedAt = created
            });
            try { db.SaveChanges(); }
            catch
            {
                File.Delete(target);
                throw;
            }
            db.ChangeTracker.Clear();
            added++;
        }
        return new ImportReport(added, duplicates, skipped);
    }

    public static IEnumerable<string> FolderImages(string folder) =>
        Directory.EnumerateFiles(folder, "*", new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Hidden
        }).Where(path => Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp");
}
