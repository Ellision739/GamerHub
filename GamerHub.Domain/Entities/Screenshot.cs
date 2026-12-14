namespace GamerHub.Domain.Entities;

public class Screenshot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? GameId { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsFavorite { get; set; }

    public Game? Game { get; set; }
    public Guid? GalleryFolderId { get; set; }
    public GalleryFolder? GalleryFolder { get; set; }
}