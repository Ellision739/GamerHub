namespace GamerHub.Application.DTOs
{
    public class DiscoveredGameDto
    {
        public string Title { get; set; } = string.Empty;
        public string ExecutablePath { get; set; } = string.Empty;
        public string? LaunchPath { get; set; }
        public string ExecutableName { get; set; } = string.Empty;
        public string? CoverUrl { get; set; }
        public string Source { get; set; } = "Unknown";
    }
}
