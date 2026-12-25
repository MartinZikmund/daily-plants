using System.Globalization;
using DailyPlants.ViewModels;

namespace DailyPlants.Tests.ViewModels;

[TestClass]
public class WeightReviewViewModelTests
{
    private static readonly WeightEntry InPounds = new() { Date = new(2026, 5, 1), Weight = 180 };
    private static readonly WeightEntry InKilograms = new() { Date = new(2026, 12, 2), Weight = 80 };

    private readonly Mock<IWeightReview> _review = new();
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;

    [TestInitialize]
    public void Initialize() => CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

    [TestCleanup]
    public void Cleanup() => CultureInfo.CurrentCulture = _culture;

    private WeightReviewViewModel Create(bool useMetric = false) =>
        new(_review.Object, [InPounds, InKilograms], OldWeights.SomePounds, useMetric);

    private static WeightReviewRowViewModel RowFor(WeightReviewViewModel viewModel, WeightEntry weight) =>
        viewModel.Rows.Single(row => row.Date == weight.Date);

    [TestMethod]
    [DataRow(false, "396.8 lb", "180.0 lb")]
    [DataRow(true, "180.0 kg", "81.6 kg")]
    public void Row_ShowsTheWeightBeforeAndAfter(bool useMetric, string now, string after)
    {
        var row = RowFor(Create(useMetric), InPounds);

        row.NowText.Should().Be(now);
        row.AfterText.Should().Be(after);
    }

    [TestMethod]
    public void Row_WhenCleared_ShowsThatNothingWillChange()
    {
        var row = RowFor(Create(), InPounds);

        row.IsSelected = false;

        row.AfterText.Should().Be(row.NowText);
    }

    [TestMethod]
    public void SuggestedRows_StartSelected()
    {
        var viewModel = Create();

        RowFor(viewModel, InPounds).IsSelected.Should().BeTrue();
        RowFor(viewModel, InKilograms).IsSelected.Should().BeFalse();
        viewModel.AreAllSelected.Should().BeNull("only some are");
    }

    [TestMethod]
    public void SelectingAll_SelectsAndClearsEveryRow()
    {
        var viewModel = Create();

        viewModel.AreAllSelected = true;
        viewModel.Rows.Should().OnlyContain(row => row.IsSelected);
        viewModel.ApplyText.Should().Contain("WeightReview_Correct");

        viewModel.AreAllSelected = false;
        viewModel.Rows.Should().OnlyContain(row => !row.IsSelected);
        viewModel.ApplyText.Should().Contain("WeightReview_KeepAll");
    }

    [TestMethod]
    public void SelectingRowsOneByOne_UpdatesSelectAll()
    {
        var viewModel = Create();

        RowFor(viewModel, InKilograms).IsSelected = true;

        viewModel.AreAllSelected.Should().BeTrue();
    }

    [TestMethod]
    public async Task Apply_CorrectsOnlyTheSelectedWeights()
    {
        await Create().ApplyAsync();

        _review.Verify(r => r.FinishWeightReviewAsync(
            It.Is<IReadOnlyCollection<DateOnly>>(dates => dates.SequenceEqual(new[] { InPounds.Date }))), Times.Once);
    }
}
