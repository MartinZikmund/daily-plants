using System.Globalization;
using MZikmund.Toolkit.WinUI.Services;

namespace DailyPlants.Tests.TestDoubles;

/// <summary>Preferences kept as the text Uno writes, so a test can hand them over between app versions.</summary>
internal sealed class StoredPreferences(Dictionary<string, string> values) : IPreferences
{
    public T Get<T>(string key, T defaultValue) => TryGet<T>(key, out var value) ? value : defaultValue;

    public bool TryGet<T>(string key, out T value)
    {
        if (values.TryGetValue(key, out var stored))
        {
            var parts = stored.Split(':', 2);
            parts[0].Should().Be(typeof(T).FullName, $"{key} is read as that type, and a mismatch crashes the app");
            value = (T)Convert.ChangeType(parts[1], typeof(T), CultureInfo.InvariantCulture);
            return true;
        }

        value = default!;
        return false;
    }

    public void Set<T>(string key, T? value) =>
        values[key] = $"{typeof(T).FullName}:{Convert.ToString(value, CultureInfo.InvariantCulture)}";

    public bool ContainsKey(string key) => values.ContainsKey(key);

    public void Remove(string key) => values.Remove(key);

    public void Clear() => values.Clear();

    public T GetComplex<T>(string key, T defaultValue) => throw new NotSupportedException();

    public bool TryGetComplex<T>(string key, out T value) => throw new NotSupportedException();

    public void SetComplex<T>(string key, T? value) => throw new NotSupportedException();
}
