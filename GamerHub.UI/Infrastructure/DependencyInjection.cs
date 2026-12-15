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

        services.AddHttpClient<SteamGenres>(http =>
        {
            http.BaseAddress = new Uri("https://store.steampowered.com/");
            http.Timeout = TimeSpan.FromSeconds(10);
            http.MaxResponseContentBufferSize = 4 * 1024 * 1024;
        });
        services.AddHttpClient<SteamGridDbService>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(10);
            http.MaxResponseContentBufferSize = 16 * 1024 * 1024;
        });
        services.AddSingleton<SteamScannerService>();
        services.AddSingleton<LocalFolderScannerService>();
        services.AddSingleton<LibraryManagerService>();
        services.AddSingleton<IGameTrackerService, GameTrackerService>();

        var root = System.IO.Path.GetDirectoryName(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString).DataSource)!;
        services.AddSingleton(sp => Preferences.Load(sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(), root));
        services.AddSingleton(sp => new JournalStore(sp.GetRequiredService<IDbContextFactory<AppDbContext>>(), root, sp.GetRequiredService<Preferences>()));
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        return services;
    }
}
