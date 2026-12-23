using GamerHub.Domain.Enums;

namespace GamerHub.Domain.Entities;

public class Game
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string CoverUrl { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
    public string ExecutableName { get; set; } = string.Empty;
    public string? CoverImagePath { get; set; }
    public bool IsFavorite { get; set; }
    public bool AlbumFavorite { get; set; }
    public string? AlbumName { get; set; }
    public bool GenresResolved { get; set; }
    public bool HasAlbum { get; set; }
    public bool MarkedRemoved { get; set; }
    public string? Genre { get; set; }
    public bool Hidden { get; set; }
    public string? LaunchPath { get; set; }
    public string? Collection { get; set; }
    public byte? Score { get; set; }
    public string? Review { get; set; }
    public string? ReviewScores { get; set; }
    public GameStatus Status { get; set; } = GameStatus.NotStarted;
    public long TotalPlayTimeSeconds { get; set; }
    public DateTime? LastPlayedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int TotalSessionsCount { get; set; }

    // Navigation properties
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
    public ICollection<Screenshot> Screenshots { get; set; } = new List<Screenshot>();
}
