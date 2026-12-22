namespace GamerHub.Domain.Entities;

public class Session
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GameId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int DurationSeconds { get; set; }
    public string? Comment { get; set; }
    public byte? Rating { get; set; } // Optional rating for the session (1-5), can be null if not rated

    // Navigation property
    public Game Game { get; set; } = null!;
}