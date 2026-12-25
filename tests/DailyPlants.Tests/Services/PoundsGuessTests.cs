namespace DailyPlants.Tests.Services;

/// <summary>Only which boxes start ticked. The person decides.</summary>
[TestClass]
public class PoundsGuessTests
{
    private static readonly WeightEntry InMay = new() { Date = new(2026, 5, 1), Weight = 180 };
    private static readonly WeightEntry InOctober = new() { Date = new(2026, 10, 1), Weight = 172 };
    private static readonly WeightEntry DecemberInPounds = new() { Date = new(2026, 12, 1), Weight = 170 };
    private static readonly WeightEntry DecemberInKilograms = new() { Date = new(2026, 12, 2), Weight = 77 };

    [TestMethod]
    public void AllPounds_SuggestsEverything() =>
        Suggest(OldWeights.AllPounds, InMay, DecemberInKilograms).Should().BeEquivalentTo([InMay, DecemberInKilograms]);

    [TestMethod]
    public void SomePounds_SuggestsOldWeightsAndNewerOnesOfTheSameSize() =>
        Suggest(OldWeights.SomePounds, InMay, InOctober, DecemberInPounds, DecemberInKilograms)
            .Should().BeEquivalentTo([InMay, InOctober, DecemberInPounds]);

    [TestMethod]
    public void SomePounds_WithNothingToCompareWith_SuggestsNothing() =>
        Suggest(OldWeights.SomePounds, DecemberInPounds, DecemberInKilograms).Should().BeEmpty();

    [TestMethod]
    [DataRow((int)OldWeights.Unclear)]
    [DataRow((int)OldWeights.Fine)]
    public void Otherwise_SuggestsNothing(int oldWeights) =>
        Suggest((OldWeights)oldWeights, InMay, DecemberInPounds).Should().BeEmpty();

    private static IEnumerable<WeightEntry> Suggest(OldWeights oldWeights, params WeightEntry[] weights)
    {
        var suggested = PoundsGuess.Suggest(weights, oldWeights);
        return weights.Where(weight => suggested.Contains(weight.Date));
    }
}
