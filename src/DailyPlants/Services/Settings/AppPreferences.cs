using MZikmund.Toolkit.WinUI.Services;

namespace DailyPlants.Services.Settings;

public class AppPreferences : IAppPreferences
{
    internal const string DailyDozenEnabledKey = "DailyDozenEnabled";
    internal const string TwentyOneTweaksEnabledKey = "TwentyOneTweaksEnabled";
    internal const string WeightTrackingEnabledKey = "WeightTrackingEnabled";
    internal const string UseMetricUnitsKey = "UseMetricUnits";
    internal const string HeightCmKey = "HeightCm";
    internal const string UnitsAreCanonicalKey = "UnitsAreCanonical";
    internal const string GoalWeightKey = "GoalWeight";
    internal const string ThemePreferenceKey = "ThemePreference";
    internal const string LanguageKey = "Language";
    internal const string DisabledItemIdsKey = "DisabledItemIds";
    internal const string HasSeenChecklistImpactWarningKey = "HasSeenChecklistImpactWarning";
    internal const string SeenTipsKey = "SeenTips";

    private readonly IPreferences _preferences;

    public AppPreferences(IPreferences preferences)
    {
        _preferences = preferences;
    }

    public bool DailyDozenEnabled
    {
        get => _preferences.Get(DailyDozenEnabledKey, true);
        set => _preferences.Set(DailyDozenEnabledKey, value);
    }

    public bool TwentyOneTweaksEnabled
    {
        get => _preferences.Get(TwentyOneTweaksEnabledKey, false);
        set => _preferences.Set(TwentyOneTweaksEnabledKey, value);
    }

    public bool WeightTrackingEnabled
    {
        get => _preferences.Get(WeightTrackingEnabledKey, false);
        set => _preferences.Set(WeightTrackingEnabledKey, value);
    }

    public bool UseMetricUnits
    {
        get => _preferences.Get(UseMetricUnitsKey, true);
        set => _preferences.Set(UseMetricUnitsKey, value);
    }

    public double? HeightCm
    {
        get
        {
            var value = _preferences.Get(HeightCmKey, double.NaN);
            return double.IsNaN(value) ? null : value;
        }
        set => _preferences.Set(HeightCmKey, value ?? double.NaN);
    }

    public double? GoalWeight
    {
        get
        {
            var value = _preferences.Get(GoalWeightKey, double.NaN);
            return double.IsNaN(value) ? null : value;
        }
        set => _preferences.Set(GoalWeightKey, value ?? double.NaN);
    }

    public int ThemePreference
    {
        get => _preferences.Get(ThemePreferenceKey, 0);
        set => _preferences.Set(ThemePreferenceKey, value);
    }

    public string? Language
    {
        get
        {
            var value = _preferences.Get(LanguageKey, string.Empty);
            return string.IsNullOrEmpty(value) ? null : value;
        }
        set => _preferences.Set(LanguageKey, value ?? string.Empty);
    }

    public string DisabledItemIds
    {
        get => _preferences.Get(DisabledItemIdsKey, string.Empty);
        set => _preferences.Set(DisabledItemIdsKey, value);
    }

    public bool HasSeenChecklistImpactWarning
    {
        get => _preferences.Get(HasSeenChecklistImpactWarningKey, false);
        set => _preferences.Set(HasSeenChecklistImpactWarningKey, value);
    }

    public bool UnitsAreCanonical
    {
        get => _preferences.Get(UnitsAreCanonicalKey, false);
        set => _preferences.Set(UnitsAreCanonicalKey, value);
    }

    public string SeenTips
    {
        get => _preferences.Get(SeenTipsKey, string.Empty);
        set => _preferences.Set(SeenTipsKey, value);
    }
}
