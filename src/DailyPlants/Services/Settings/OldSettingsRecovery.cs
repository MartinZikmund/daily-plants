using System.Globalization;

namespace DailyPlants.Services.Settings;

/// <param name="Weights">What to do about the weights in the database.</param>
/// <param name="Failure">Why the settings couldn't be moved this time. The next start tries again.</param>
internal sealed record OldSettingsResult(OldWeights Weights, Exception? Failure = null)
{
    public static OldSettingsResult NothingToDo { get; } = new(OldWeights.Fine);
}

/// <summary>
/// Brings back the settings Uno 7 left behind on iOS. Versions up to 0.6 wrote them in one place, 0.7
/// looks in another, and 0.7.29 shipped without moving them. It runs before anything reads a setting,
/// and every step can be repeated, so the app may be closed at any point.
/// </summary>
internal static class OldSettingsRecovery
{
    /// <summary>
    /// Keeps the answer to "were the weights in pounds?" once the old settings are gone. The database
    /// is only opened later, and the app may be closed in between.
    /// </summary>
    internal const string OldWeightsKey = "WeightsFromVersion05";

    /// <summary>Uno's own key. It reads it in the Application constructor, before the app's settings.</summary>
    private const string UnoLanguageKey = "__Uno.PrimaryLanguageOverride";

    private const string True = "System.Boolean:True";
    private const string False = "System.Boolean:False";
    private const string NumberPrefix = "System.Double:";
    private const string WholeNumberPrefix = "System.Int32:";

    /// <summary>Nobody is 100 inches tall, so from here on a height is in centimetres.</summary>
    private const double SmallestHeightInCentimetres = 100;

    public static OldSettingsResult Run(ISettingsPlaces places)
    {
        var weights = OldWeights.Fine;
        try
        {
            weights = DescribeOldWeights(places);
            RestoreSwitchesNobodyTouched(places);
            RestoreLanguageAtStart(places);

            if (UsedPoundsIn05(places))
            {
                places.WriteNew(OldWeightsKey, WholeNumberPrefix + (int)weights);
                ConvertHeightAndGoal(places);
            }

            places.MoveOldToNew();
            return new(weights);
        }
        catch (Exception ex)
        {
            // Lost settings are bad, an app that doesn't start is worse. The old values are still there.
            return new(weights, ex);
        }
    }

    /// <summary>0.6 marked the numbers as metric after converting them. 0.5 didn't know the mark.</summary>
    private static bool UsedPoundsIn05(ISettingsPlaces places) =>
        places.ReadOld(AppPreferences.UseMetricUnitsKey) == False
        && places.ReadOld(AppPreferences.UnitsAreCanonicalKey) != True;

    private static OldWeights DescribeOldWeights(ISettingsPlaces places)
    {
        // Looked up only once: moving the settings changes what the checks below see.
        if (places.ReadNew(OldWeightsKey) is { } known)
        {
            return (OldWeights)int.Parse(known[WholeNumberPrefix.Length..], CultureInfo.InvariantCulture);
        }

        if (!UsedPoundsIn05(places))
        {
            return OldWeights.Fine;
        }

        if (IsHeightInCentimetres(places) || MayHaveImportedBackup(places))
        {
            return OldWeights.Unclear;
        }

        // Weights can't be typed until weight tracking is turned on, and turning it on writes the key.
        return places.ReadNew(AppPreferences.WeightTrackingEnabledKey) is null
            ? OldWeights.AllPounds
            : OldWeights.SomePounds;
    }

    private static bool IsHeightInCentimetres(ISettingsPlaces places) =>
        ReadNumber(places.ReadOld(AppPreferences.HeightCmKey)) >= SmallestHeightInCentimetres;

    /// <summary>An import writes every setting and may have replaced the weights with converted ones.</summary>
    private static bool MayHaveImportedBackup(ISettingsPlaces places) =>
        places.ReadNew(AppPreferences.TwentyOneTweaksEnabledKey) is not null
        && places.ReadNew(AppPreferences.WeightTrackingEnabledKey) is not null
        && places.ReadNew(AppPreferences.HeightCmKey) is not null
        && places.ReadNew(AppPreferences.GoalWeightKey) is not null
        && places.ReadNew(AppPreferences.ThemePreferenceKey) is not null;

    /// <summary>
    /// Just opening Settings in 0.7 writes "on" for these two, which would beat the old "off". It only
    /// counts as a choice if the person also changed something next to them.
    /// </summary>
    private static void RestoreSwitchesNobodyTouched(ISettingsPlaces places)
    {
        if (places.ReadNew(AppPreferences.TwentyOneTweaksEnabledKey) is not null
            || places.ReadNew(AppPreferences.WeightTrackingEnabledKey) is not null
            || places.ReadNew(AppPreferences.HeightCmKey) is not null
            || places.ReadNew(AppPreferences.GoalWeightKey) is not null)
        {
            return;
        }

        foreach (var key in new[] { AppPreferences.DailyDozenEnabledKey, AppPreferences.UseMetricUnitsKey })
        {
            if (places.ReadOld(key) == False && places.ReadNew(key) == True)
            {
                places.RemoveNew(key);
            }
        }
    }

    /// <summary>
    /// 0.7.29 lost the chosen language and stored the phone's language for Uno instead. If that stayed,
    /// dates and numbers would follow it until the app is started a second time.
    /// </summary>
    private static void RestoreLanguageAtStart(ISettingsPlaces places)
    {
        if (places.ReadOld(AppPreferences.LanguageKey) is not null
            && places.ReadNew(AppPreferences.LanguageKey) is null)
        {
            places.RemoveNew(UnoLanguageKey);
        }
    }

    private static void ConvertHeightAndGoal(ISettingsPlaces places)
    {
        if (!IsHeightInCentimetres(places))
        {
            Convert(places, AppPreferences.HeightCmKey, inches => inches.DisplayToCentimetres(useMetric: false));
            Convert(places, AppPreferences.GoalWeightKey, pounds => pounds.DisplayToKilograms(useMetric: false));
        }

        places.WriteNew(AppPreferences.UnitsAreCanonicalKey, True);
    }

    /// <summary>Always starts from the old value, so repeating it can't convert twice.</summary>
    private static void Convert(ISettingsPlaces places, string key, Func<double, double> toMetric)
    {
        if (places.ReadNew(key) is null && ReadNumber(places.ReadOld(key)) is { } typed)
        {
            places.WriteNew(key, NumberPrefix + toMetric(typed).ToString(CultureInfo.InvariantCulture));
        }
    }

    private static double? ReadNumber(string? stored) =>
        stored?.StartsWith(NumberPrefix, StringComparison.Ordinal) == true
        && double.TryParse(stored.AsSpan(NumberPrefix.Length), CultureInfo.InvariantCulture, out var number)
        && !double.IsNaN(number)
            ? number
            : null;
}
