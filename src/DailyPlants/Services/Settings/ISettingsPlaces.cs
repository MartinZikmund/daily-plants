namespace DailyPlants.Services.Settings;

/// <summary>
/// The two places an updated iOS app can have settings in: where Uno 6 kept them, and where Uno 7
/// looks for them. Values are the text Uno stores, such as <c>System.Boolean:True</c>.
/// </summary>
internal interface ISettingsPlaces
{
    string? ReadOld(string key);

    string? ReadNew(string key);

    void WriteNew(string key, string value);

    void RemoveNew(string key);

    /// <summary>
    /// Moves every old value whose key isn't in the new place yet, then deletes the old ones.
    /// </summary>
    /// <exception cref="IOException">The new place could not be saved. The old values are still there.</exception>
    void MoveOldToNew();
}
