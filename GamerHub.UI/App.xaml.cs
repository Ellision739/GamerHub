using GamerHub.Infrastructure.Persistence;
using GamerHub.UI.Infrastructure;
using GamerHub.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace GamerHub.UI;

public partial class App : System.Windows.Application
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);

    public App()
    {
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) =>
        {
            if (SystemParameters.HighContrast || sender is not Window window) return;
            var handle = new WindowInteropHelper(window).Handle;
            int dark = 1, caption = 0x1C1013;
            DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
            DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
        }));
    }

    private readonly CancellationTokenSource _shutdown = new();
    private ServiceProvider? _services;
    private Mutex? _instance;
    private EventWaitHandle? _activate;
    private RegisteredWaitHandle? _wait;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            _instance = new Mutex(false, @"Local\GamerHub.GameJournal", out var first);
            _activate = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GamerHub.Open");
            if (!first)
            {
                _activate.Set();
                Shutdown();
                return;
            }

            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true)
                .Build();

            _services = new ServiceCollection()
                .AddSingleton<IConfiguration>(configuration)
                .AddLogging(builder => builder.AddDebug())
                .AddGamerHubUi(AppDbContextFactory.ConnectionString())
                .BuildServiceProvider();

            var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
            await Task.Run(async () =>
            {
                await using var db = await factory.CreateDbContextAsync();
                await db.Database.MigrateAsync();
                _services.GetRequiredService<JournalStore>().UpgradeAlbumNames();
            });

            var window = _services.GetRequiredService<MainWindow>();
            window.Closed += (_, _) => _shutdown.Cancel();
            _wait = ThreadPool.RegisterWaitForSingleObject(_activate, (_, _) =>
                Dispatcher.InvokeAsync(window.Restore), null, Timeout.Infinite, false);
            window.Start(e.Args.Contains("--tray"));
            await _services.GetRequiredService<IGameTrackerService>().RunAsync(_shutdown.Token);
            Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.GetBaseException().Message, T("Ошибка GameJournal", "GameJournal error"), MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _wait?.Unregister(null);
        _activate?.Dispose();
        _shutdown.Dispose();
        _services?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
