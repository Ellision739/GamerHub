using GamerHub.Application.Interfaces;
using GamerHub.Application.Services;
using GamerHub.Infrastructure.Persistence;
using GamerHub.Infrastructure.Persistence.Repositories;
using GamerHub.Infrastructure.Services;
using GamerHub.UI.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Windows;

namespace GamerHub.UI;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        var services = new ServiceCollection();
        var serviceProvider = ConfigureServices(services);
        var window = serviceProvider.GetRequiredService<MainWindow>();
        window.Show();
    }

    public IServiceProvider ConfigureServices(IServiceCollection services)
    {
        var configBuilder = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json")
            .Build();

        var defaultConnectionString = configBuilder.GetConnectionString("DefaultConnection");

        services.AddDbContextFactory<AppDbContext>(options =>
            options.UseNpgsql(defaultConnectionString));

        services.AddTransient<IGameRepository, GameRepository>();
        services.AddTransient<IGameService, GameService>();
        services.AddTransient<IProcessTracker, ProcessTracker>();

        services.AddTransient<MainViewModel>();
        services.AddTransient<MainWindow>();

        return services.BuildServiceProvider();
    }
}