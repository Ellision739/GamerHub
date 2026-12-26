using Microsoft.EntityFrameworkCore;
using System.IO;

namespace GamerHub.UI.Services;

public sealed partial class JournalStore
{
    private static void CheckName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || SafeName(name) != name)
            throw new ArgumentException(T("Введите допустимое имя файла Windows до 80 символов.", "Enter a valid Windows file name up to 80 characters."));
    }

    private static void CheckDestination(string path)
    {
        if (File.Exists(path) || Directory.Exists(path))
            throw new IOException(T("Такое имя уже занято.", "This name is already in use."));
    }

    public string RenamePhoto(Guid id, string name)
    {
        lock (_folders)
        {
            using var db = factory.CreateDbContext();
            var shot = db.Screenshots.AsTracking().Single(p => p.Id == id);
            var old = shot.FilePath;
            var extension = Path.GetExtension(old);
            if (extension.Length > 0 && name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                name = name[..^extension.Length];
            CheckName(name);
            var target = Path.Combine(Path.GetDirectoryName(old)!, name + extension);
            if (target == old) return old;
            if (!old.Equals(target, StringComparison.OrdinalIgnoreCase)) CheckDestination(target);
            File.Move(old, target);
            try { shot.FilePath = target; db.SaveChanges(); }
            catch { File.Move(target, old); throw; }
            return target;
        }
    }

    public void RenameAlbum(Guid id, string name)
    {
        CheckName(name);
        lock (_folders)
        {
            using var db = factory.CreateDbContext();
            var folder = db.GalleryFolders.AsTracking().SingleOrDefault(f => f.Id == id);
            if (db.GalleryFolders.Where(f => f.Id != id).Select(f => f.Name).AsEnumerable()
                .Concat(db.Games.Where(g => g.Id != id && (g.HasAlbum || g.Screenshots.Any())).Select(g => g.AlbumName ?? g.Title))
                .Contains(name, StringComparer.OrdinalIgnoreCase))
                throw new IOException(T("Такая папка уже есть.", "This folder already exists."));
            if (folder != null) folder.Name = name;
            else db.Games.AsTracking().Single(g => g.Id == id).AlbumName = name;

            var shots = db.Screenshots.AsTracking().Where(p => p.GameId == id || p.GalleryFolderId == id).ToArray();
            if (shots.Length == 0 && !_folders.ContainsKey(id))
            {
                db.SaveChanges();
                return;
            }
            var old = ImageFolder(id);
            var next = Path.Combine(ScreenshotsRoot, name);
            if (old == next) { db.SaveChanges(); return; }
            if (!old.Equals(next, StringComparison.OrdinalIgnoreCase)) CheckDestination(next);
            var owned = shots.Where(p => old.Equals(Path.GetDirectoryName(p.FilePath), StringComparison.OrdinalIgnoreCase)).ToArray();
            var files = owned.Select(s => s.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (File.GetAttributes(old).HasFlag(FileAttributes.ReparsePoint) ||
                Directory.EnumerateFileSystemEntries(old).Any(f => !files.Contains(f)))
                throw new IOException(T("В папке есть сторонние файлы. Переместите их перед переименованием.",
                    "Move unrelated files out of this folder before renaming it."));
            Directory.Move(old, next);
            try
            {
                foreach (var shot in owned) shot.FilePath = Path.Combine(next, Path.GetFileName(shot.FilePath));
                db.SaveChanges();
                _folders[id] = next;
            }
            catch { Directory.Move(next, old); throw; }
        }
    }
}
