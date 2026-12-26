using GamerHub.Domain.Entities;

namespace GamerHub.UI.Services;

public interface IGameTrackerService
{
    event Action<Game?, DateTime?>? GameChanged;
    event Action<Guid, Game, DateTime>? SessionSaved;
    event Action<Guid>? SessionFinished;
    event Action<string>? ScanStatus;
    void Refresh(bool scan = false, bool notify = true);
    Task RunAsync(CancellationToken token);
}
