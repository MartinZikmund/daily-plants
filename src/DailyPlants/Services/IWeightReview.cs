using DailyPlants.Models;

namespace DailyPlants.Services;

/// <summary>
/// The one-time question about weights that 0.7 on iOS left in pounds but counts as kilograms.
/// </summary>
public interface IWeightReview
{
    /// <summary>The weights still waiting for an answer, as stored. Empty once answered.</summary>
    Task<IReadOnlyList<WeightEntry>> GetWeightsToReviewAsync();

    /// <summary>
    /// Converts the weights of <paramref name="inPounds"/> to kilograms, leaves the others alone
    /// and closes the question for good.
    /// </summary>
    Task FinishWeightReviewAsync(IReadOnlyCollection<DateOnly> inPounds);
}
