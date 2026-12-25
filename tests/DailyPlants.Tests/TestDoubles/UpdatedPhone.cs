using DailyPlants.ViewModels;
using SQLite;

namespace DailyPlants.Tests.TestDoubles;

/// <summary>
/// One iPhone going through app updates. Each version runs the app's real storage code against the
/// settings place that version used, so what it leaves behind is what it leaves on a real phone.
/// </summary>
internal sealed class UpdatedPhone : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"DailyPlants-Phone-{Guid.NewGuid():N}.db");

    /// <summary>Where Uno keeps the language it applies before the app can read its own setting.</summary>
    private const string UnoLanguageKey = "__Uno.PrimaryLanguageOverride";

    private const string PhoneLanguage = "en";

    public FakeSettingsPlaces Settings { get; } = new();

    /// <summary>The language of dates and numbers at the next start.</summary>
    public string? LanguageAtStart => Settings.New.GetValueOrDefault(UnoLanguageKey)?.Split(':')[1];

    /// <summary>What the app reads after an update to 0.7 or later.</summary>
    public AppPreferences Preferences => new(new StoredPreferences(Settings.New));

    private AppPreferences OldPreferences => new(new StoredPreferences(Settings.Old));

    /// <summary>0.5 stored whatever was typed, and its database was at version 2.</summary>
    public async Task UseVersion05Async(Action<AppPreferences> choose, params (DateOnly Date, double Typed)[] weights)
    {
        choose(OldPreferences);
        ApplyLanguage(Settings.Old, OldPreferences);

        var seed = Open(new FakeAppPreferences(), OldWeights.Fine);
        await seed.InitializeAsync();
        foreach (var (date, typed) in weights)
        {
            await seed.SaveWeightEntryAsync(new WeightEntry { Date = date, Weight = typed });
        }

        await ExecuteAsync("PRAGMA user_version = 2");
    }

    /// <summary>0.6 converted the numbers, still in the old place.</summary>
    public async Task UseVersion06Async(Action<AppPreferences>? choose = null)
    {
        await Open(OldPreferences, OldWeights.Fine).InitializeAsync();
        choose?.Invoke(OldPreferences);
        ApplyLanguage(Settings.Old, OldPreferences);
    }

    /// <summary>0.7.29 looked only in the new place, which was empty.</summary>
    public async Task UseVersion0729Async(Action<AppPreferences>? choose = null, params (DateOnly Date, double Kilograms)[] weights)
    {
        var service = Open(Preferences, OldWeights.Fine);
        await service.InitializeAsync();
        choose?.Invoke(Preferences);
        ApplyLanguage(Settings.New, Preferences);
        foreach (var (date, kilograms) in weights)
        {
            await service.SaveWeightEntryAsync(new WeightEntry { Date = date, Weight = kilograms });
        }

        Settings.Save();
    }

    public async Task OpenSettingsPageAsync()
    {
        Mock<ILocalizationService> localization = new();
        localization.SetupGet(l => l.SupportedLanguages).Returns([new LanguageOption { Code = "en" }]);
        localization.SetupGet(l => l.CurrentLanguage).Returns("en");

        await new SettingsViewModel(Preferences, Mock.Of<IExportService>(), localization.Object).LoadSettingsAsync();
        Settings.Save();
    }

    public async Task ImportOnVersion0729Async(string json)
    {
        await UseVersion0729Async();
        var result = await new ExportService(Open(Preferences, OldWeights.Fine), Preferences).ImportFromJsonAsync(json);
        result.ErrorMessage.Should().BeNull();
        Settings.Save();
    }

    /// <summary>Starts the version with the fix.</summary>
    public async Task<SqliteDataService> StartFixedVersionAsync()
    {
        var service = Open(Preferences, OldSettingsRecovery.Run(Settings).Weights);
        await service.InitializeAsync();
        return service;
    }

    public async Task<double[]> ReadWeightsAsync()
    {
        SQLiteAsyncConnection connection = new(_dbPath);
        var weights = await connection.QueryScalarsAsync<double>("SELECT Weight FROM WeightEntries ORDER BY Date");
        await connection.CloseAsync();
        return [.. weights];
    }

    public async Task ExecuteAsync(string sql)
    {
        SQLiteAsyncConnection connection = new(_dbPath);
        await connection.ExecuteAsync(sql);
        await connection.CloseAsync();
    }

    public void Dispose()
    {
        try
        {
            File.Delete(_dbPath);
        }
        catch (IOException)
        {
            // SQLite may still hold the file; it's in the temp folder either way.
        }
    }

    /// <summary>Every version stores the language it starts in, chosen or not.</summary>
    private static void ApplyLanguage(Dictionary<string, string> place, AppPreferences preferences) =>
        place[UnoLanguageKey] = $"System.String:{preferences.Language ?? PhoneLanguage}";

    private SqliteDataService Open(IAppPreferences preferences, OldWeights oldWeights) =>
        new(preferences, _dbPath, oldWeights);
}
