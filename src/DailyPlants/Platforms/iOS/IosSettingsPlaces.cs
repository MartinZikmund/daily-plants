using DailyPlants.Services.Settings;
using Foundation;
using Uno.Storage;

namespace DailyPlants;

/// <summary>
/// Uno 6 kept settings in the app's standard defaults, Uno 7 keeps them in a suite of its own:
/// https://platform.uno/docs/articles/migrating-to-uno-7/app-startup.html
/// </summary>
internal sealed class IosSettingsPlaces : ISettingsPlaces
{
    private const string NewSuite = "UnoApplicationData";

    private readonly NSUserDefaults _old = NSUserDefaults.StandardUserDefaults;
    private readonly NSUserDefaults _new = new(NewSuite, NSUserDefaultsType.SuiteName);

    // Not StringForKey: on a suite it also finds values from the standard defaults, and telling the two
    // places apart is the whole point.
    public string? ReadOld(string key) => Read(_old, NSBundle.MainBundle.BundleIdentifier!, key);

    public string? ReadNew(string key) => Read(_new, NewSuite, key);

    public void WriteNew(string key, string value) => _new.SetString(value, key);

    public void RemoveNew(string key) => _new.RemoveObject(key);

    public void MoveOldToNew()
    {
        // Moving deletes the old values, so whatever was worked out from them has to be safe first.
        if (!_new.Synchronize())
        {
            throw new IOException("The recovered settings could not be saved.");
        }

        ApplicationDataMigrator.MigrateSettings();
    }

    private static string? Read(NSUserDefaults defaults, string domain, string key) =>
        defaults.PersistentDomainForName(domain)?.ObjectForKey((NSString)key)?.ToString();
}
