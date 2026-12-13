using GamerHub.Application.Interfaces;
using GamerHub.Application.Services;
using GamerHub.Infrastructure.Persistence;
using GamerHub.Infrastructure.Persistence.Repositories;
using GamerHub.Infrastructure.Services;
using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GamerHub.UI.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddGamerHubUi(this IServiceCollection services, string connectionString)
    {
        services.AddDbContextFactory<AppDbContext>(options =>
            options.UseSqlite(connectionString));

        services.AddTransient<IGameRepository, GameRepository>();
        services.AddTransient<IGameService, GameService>();
        services.AddTransient<IProcessTracker, ProcessTracker>();

        services.AddHttpClient<SteamGridDbService>();
        services.AddSingleton<SteamScannerService>();
        services.AddSingleton<LocalFolderScannerService>();
        services.AddSingleton<LibraryManagerService>();
        services.AddSingleton<IGameTrackerService, GameTrackerService>();

        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<LibraryViewModel>();
        services.AddSingleton<GalleryViewModel>();
        services.AddSingleton<StatisticsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        return services;
    }
}
