using DailyPlants.Helpers;
using DailyPlants.Services;
using DailyPlants.Services.Settings;
using DailyPlants.Services.Tips;
using DailyPlants.ViewModels;
using DailyPlants.Views;
using MZikmund.Toolkit.WinUI.Services;
using Uno.Extensions.Hosting;
using Uno.Resizetizer;

namespace DailyPlants;

public partial class App : Application
{
    /// <summary>
    /// Covers the window before the host exists - the handlers registered in the constructor can
    /// fire that early. Once the host is up, <see cref="Log"/> switches to its pipeline.
    /// </summary>
    private readonly ILoggerFactory _bootstrapLoggerFactory;

    private readonly ILogger<App> _bootstrapLogger;

    /// <summary>
    /// Initializes the singleton application object. This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        this.InitializeComponent();

        // Built before the host: the handlers registered below can fire before it exists.
        _bootstrapLoggerFactory = LoggerFactory.Create(builder => builder.AddDebug());
        _bootstrapLogger = _bootstrapLoggerFactory.CreateLogger<App>();

        RegisterGlobalExceptionHandlers();
    }

    /// <summary>Serilog's pipeline once the host is up, and the bootstrap logger until then.</summary>
    private ILogger Log => Host?.Services.GetService<ILogger<App>>() ?? _bootstrapLogger;

    public Window? MainWindow { get; private set; }

    protected IHost? Host { get; private set; }

    /// <summary>What an update from Uno 6 left to do. Only the iOS head sets it.</summary>
    internal OldSettingsResult OldSettings { get; init; } = OldSettingsResult.NothingToDo;

    private readonly TaskCompletionSource _startupDialogsClosed = new();

    /// <summary>Completes once no start-up dialog is open, so the teaching tips don't open over one.</summary>
    internal Task StartupDialogsClosed => _startupDialogsClosed.Task;

    /// <summary>
    /// Gets the current App instance.
    /// </summary>
    public static new App Current => (App)Application.Current;

    /// <summary>
    /// Gets the service provider for dependency injection.
    /// </summary>
    public IServiceProvider? Services => Host?.Services;

    /// <summary>
    /// Records crashes to the local log so a user-reported failure has a trail to follow.
    /// Nothing here marks an exception handled: the goal is diagnosis, not hiding faults.
    /// </summary>
    private void RegisterGlobalExceptionHandlers()
    {
        UnhandledException += (_, e) =>
            Log.LogError(e.Exception, "Unhandled UI exception");

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.LogError(e.ExceptionObject as Exception, "Unhandled exception");

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.LogError(e.Exception, "Unobserved task exception");
            e.SetObserved();
        };
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        // OnLaunched must be async void, so nothing may escape it.
        try
        {
            await LaunchAsync(args);
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "Application startup failed");
            throw;
        }
    }

    private async Task LaunchAsync(LaunchActivatedEventArgs args)
    {
        var builder = this.CreateBuilder(args)
            .Configure(host => host
#if DEBUG
                // Switch to Development environment when running in DEBUG
                .UseEnvironment(Environments.Development)
#endif
                .UseSerilog(consoleLoggingEnabled: true, fileLoggingEnabled: true)
                .UseLogging(configure: (context, logging) => logging
                    .SetMinimumLevel(context.HostingEnvironment.IsDevelopment() ? LogLevel.Debug : LogLevel.Information))
                .ConfigureServices((context, services) =>
                {
                    // Register services
                    services.AddSingleton<IPreferences, Preferences>();
                    services.AddSingleton<IAppPreferences, AppPreferences>();
                    services.AddSingleton<SqliteDataService>(provider =>
                        new(provider.GetRequiredService<IAppPreferences>(), OldSettings.Weights));
                    services.AddSingleton<IDataService>(provider => provider.GetRequiredService<SqliteDataService>());
                    services.AddSingleton<IWeightReview>(provider => provider.GetRequiredService<SqliteDataService>());
                    services.AddSingleton<ILocalizationService, LocalizationService>();
                    services.AddSingleton<IAchievementService, AchievementService>();
                    services.AddSingleton<ITipService, TipService>();
                    services.AddTransient<IExportService, ExportService>();

                    // Resources feed
                    services.AddSingleton(TimeProvider.System);
                    services.AddSingleton(_ =>
                    {
                        HttpClient client = new() { Timeout = TimeSpan.FromSeconds(15) };
                        client.DefaultRequestHeaders.UserAgent.ParseAdd("DailyPlants");
                        return client;
                    });
                    services.AddSingleton<IFeedCache, JsonFeedCache>();
                    services.AddSingleton<IFeedService, FeedService>();
                    services.AddSingleton<IAppNavigator, AppNavigator>();
                })
            );
        MainWindow = builder.Window;

#if DEBUG
        MainWindow.UseStudio();
#endif
        MainWindow.SetWindowIcon();

        Host = builder.Build();

        if (OldSettings.Failure is { } settingsFailure)
        {
            Log.LogError(settingsFailure, "The settings from before the update could not be moved, trying again next time");
        }

        var databaseFailure = await InitializeDataAsync();

        // Initialize localization (must be done before UI is created)
        try
        {
            var localizationService = Host.Services.GetRequiredService<ILocalizationService>();
            await localizationService.InitializeAsync();
        }
        catch (Exception ex)
        {
            // The app is usable in the default language; a failure here must not block launch.
            Log.LogError(ex, "Localization initialization failed");
        }

        // Do not repeat app initialization when the Window already has content,
        // just ensure that the window is active
        if (MainWindow.Content is not ShellView windowShell)
        {
            // Create a Frame to act as the navigation context and navigate to the first page
            windowShell = new ShellView(MainWindow);

            // Place the frame in the current Window
            MainWindow.Content = windowShell;
        }

        // Apply saved theme preference
        var appPreferences = Host.Services.GetRequiredService<IAppPreferences>();
        SettingsViewModel.ApplyTheme(appPreferences.ThemePreference);

        // Ensure the current window is active
        MainWindow.Activate();

        if (databaseFailure is not null)
        {
            await ShowDatabaseFailureAsync(databaseFailure);
        }
        else
        {
            await AskAboutOldWeightsAsync();
        }

        _startupDialogsClosed.TrySetResult();
    }

    /// <summary>
    /// 0.7.29 on iOS counted some weights in pounds as kilograms. Which ones can't be known for sure, so
    /// the person confirms them once. Closing the app or choosing "Later" asks again at the next start.
    /// </summary>
    private async Task AskAboutOldWeightsAsync()
    {
        if (OldSettings.Weights == OldWeights.Fine)
        {
            return;
        }

        try
        {
            var review = Host!.Services.GetRequiredService<IWeightReview>();
            var weights = await review.GetWeightsToReviewAsync();
            if (weights.Count == 0)
            {
                return;
            }

            var useMetric = Host.Services.GetRequiredService<IAppPreferences>().UseMetricUnits;
            WeightReviewDialog dialog = new(new(review, weights, OldSettings.Weights, useMetric))
            {
                XamlRoot = MainWindow?.Content?.XamlRoot,
                RequestedTheme = (MainWindow?.Content as FrameworkElement)?.ActualTheme ?? ElementTheme.Default
            };

            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                await dialog.ViewModel.ApplyAsync();
            }
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "Could not review the weights from before the update");
        }
    }

    /// <summary>
    /// Brings up the database and achievement state, returning the failure if either could
    /// not start. A dead data layer used to be swallowed into a Debug.WriteLine that is
    /// stripped from Release builds, leaving the app silently broken.
    /// </summary>
    private async Task<Exception?> InitializeDataAsync()
    {
        try
        {
            var dataService = Host!.Services.GetRequiredService<IDataService>();
            await dataService.InitializeAsync();

            var achievementService = Host.Services.GetRequiredService<IAchievementService>();
            await achievementService.InitializeAsync();

            // Achievements were previously only ever evaluated two seconds after a diary
            // tap, so anything that became true after the last tap of the day went
            // unawarded until the next one.
            await achievementService.CheckAndAwardAchievementsAsync();

            return null;
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "Database initialization failed");
            return ex;
        }
    }

    /// <summary>
    /// The exception text is appended rather than dropped into the middle of a sentence, so
    /// translations do not have to bend a grammatical case around it.
    /// </summary>
    private string DescribeDatabaseFailure(Exception failure)
    {
        // Serilog owns the log file, so the app no longer has a path to quote.
        var explanation = Localizer.GetString("Database_FailureMessageNoLog");

        return explanation + Environment.NewLine + Environment.NewLine + failure.Message;
    }

    /// <summary>
    /// Where Serilog's file sink writes, asked of the host rather than recomposed - the two
    /// drifting apart is exactly what made the old hand-rolled path unreliable. Null when the
    /// head has no file manager to open it with, or the host is not up.
    /// </summary>
    private string? ResolveLogFolder()
    {
        if (!FolderLauncher.IsSupported)
        {
            return null;
        }

        try
        {
            var path = Host?.Services.GetService<IHostEnvironment>()?.GetAppDataPath();
            return string.IsNullOrWhiteSpace(path) || !Directory.Exists(path) ? null : path;
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "Could not resolve the log folder");
            return null;
        }
    }

    private async Task ShowDatabaseFailureAsync(Exception failure)
    {
        try
        {
            var dialog = new ContentDialog
            {
                Title = Localizer.GetString("Database_FailureTitle"),
                Content = DescribeDatabaseFailure(failure),
                CloseButtonText = Localizer.GetString("Database_FailureContinue"),
                XamlRoot = MainWindow?.Content?.XamlRoot
            };

            if (ResolveLogFolder() is { } logFolder)
            {
                dialog.SecondaryButtonText = Localizer.GetString("Database_FailureOpenLogs");

                // Cancelled so the folder opens beside the dialog rather than instead of it -
                // the message is what the user will be asked to quote.
                dialog.SecondaryButtonClick += async (sender, args) =>
                {
                    args.Cancel = true;
                    await FolderLauncher.OpenAsync(logFolder, Log);
                };
            }

            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "Could not show the database failure dialog");
        }
    }
}
