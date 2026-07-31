using GamerHub.Application.Interfaces;
using GamerHub.Application.Services;
using GamerHub.Infrastructure.Persistence;
using GamerHub.Infrastructure.Persistence.Repositories;
using GamerHub.Infrastructure.Services;
using GamerHub.UI.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GamerHub.UI.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddGamerHubUi(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        services.AddDbContextFactory<AppDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddTransient<IGameRepository, GameRepository>();
        services.AddTransient<IGameService, GameService>();
        services.AddTransient<IProcessTracker, ProcessTracker>();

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
