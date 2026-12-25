using DailyPlants.Models;
using DailyPlants.Services.Settings;

namespace DailyPlants.Services;

/// <summary>
/// Guesses which weights are still in pounds, to have their boxes ticked when the app asks. It never
/// decides anything on its own.
/// </summary>
internal static class PoundsGuess
{
    /// <summary>
    /// The day the first 0.7 build came out. Weights can only be typed for today, so anything older
    /// was typed in 0.5.
    /// </summary>
    private static readonly DateOnly FirstDayOf07 = new(2026, 11, 20);

    public static IReadOnlySet<DateOnly> Suggest(IReadOnlyList<WeightEntry> weights, OldWeights oldWeights) =>
        oldWeights switch
        {
            OldWeights.AllPounds => weights.Select(weight => weight.Date).ToHashSet(),
            OldWeights.SomePounds => SuggestOldAndSimilar(weights),
            _ => new HashSet<DateOnly>()
        };

    private static HashSet<DateOnly> SuggestOldAndSimilar(IReadOnlyList<WeightEntry> weights)
    {
        var pounds = weights.Where(weight => weight.Date < FirstDayOf07).Select(weight => weight.Weight).Order().ToList();
        if (pounds.Count == 0)
        {
            return [];
        }

        // Kilograms are 2.2 times smaller. The limit sits halfway, further than anyone's weight moves.
        var limit = pounds[pounds.Count / 2] / Math.Sqrt(UnitConverter.PoundsPerKilogram);

        return weights
            .Where(weight => weight.Date < FirstDayOf07 || weight.Weight > limit)
            .Select(weight => weight.Date)
            .ToHashSet();
    }
}
