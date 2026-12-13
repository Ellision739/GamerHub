using GamerHub.Domain.Entities;

namespace GamerHub.UI.Services;

public interface IGameTrackerService
{
    event Action<Game?, DateTime?>? GameChanged;
    Task RunAsync(CancellationToken token);
}
