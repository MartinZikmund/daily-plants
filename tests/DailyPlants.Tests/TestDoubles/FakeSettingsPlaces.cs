namespace DailyPlants.Tests.TestDoubles;

/// <summary>
/// An iPhone's two settings places in memory. Moving follows Uno 7.0's own
/// <c>LegacySettingsMigration</c>, and the app can be killed at any single write.
/// </summary>
internal sealed class FakeSettingsPlaces : ISettingsPlaces
{
    private Dictionary<string, string> _savedNew = [];
    private int? _writesLeft;

    public Dictionary<string, string> Old { get; } = [];

    public Dictionary<string, string> New { get; private set; } = [];

    /// <summary>The new place refuses to save, as on a full or damaged disk.</summary>
    public bool CannotSave { get; set; }

    public bool WasKilled { get; private set; }

    /// <summary>Lets this many writes through, then kills the app at the next one.</summary>
    public void KillAfter(int writes) => _writesLeft = writes;

    /// <summary>Starts the app again, with or without the writes iOS hadn't saved yet.</summary>
    public void Restart(bool keepUnsaved)
    {
        if (!keepUnsaved)
        {
            New = new(_savedNew);
        }

        _writesLeft = null;
        WasKilled = false;
        Save();
    }

    public void Save() => _savedNew = new(New);

    public string? ReadOld(string key) => Old.GetValueOrDefault(key);

    public string? ReadNew(string key) => New.GetValueOrDefault(key);

    public void WriteNew(string key, string value)
    {
        CountWrite();
        New[key] = value;
    }

    public void RemoveNew(string key)
    {
        CountWrite();
        New.Remove(key);
    }

    public void MoveOldToNew()
    {
        var keys = Old.Keys.ToList();

        foreach (var key in keys.Where(key => !New.ContainsKey(key)))
        {
            WriteNew(key, Old[key]);
        }

        CountWrite();
        if (CannotSave)
        {
            throw new IOException("The migrated application settings could not be saved.");
        }

        Save();

        foreach (var key in keys)
        {
            CountWrite();
            Old.Remove(key);
        }
    }

    private void CountWrite()
    {
        if (WasKilled || _writesLeft == 0)
        {
            WasKilled = true;
            throw new OperationCanceledException("The app was killed.");
        }

        _writesLeft--;
    }
}
