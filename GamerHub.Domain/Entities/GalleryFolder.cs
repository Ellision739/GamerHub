namespace GamerHub.Domain.Entities;

public class GalleryFolder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public bool IsFavorite { get; set; }
    public string Name { get; set; } = string.Empty;
    public ICollection<Screenshot> Screenshots { get; set; } = [];
}
