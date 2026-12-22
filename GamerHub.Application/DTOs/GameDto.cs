using GamerHub.Domain.Enums;

namespace GamerHub.Application.DTOs;

public class GameDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = null!;
    public string ExecutablePath { get; set; } = null!;
    public string? CoverUrl { get; set; }
    public TimeSpan TotalPlayTime { get; set; }
    public GameStatus Status { get; set; }
}