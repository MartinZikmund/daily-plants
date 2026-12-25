using System.Globalization;
using DailyPlants.Helpers;
using DailyPlants.Models;
using DailyPlants.Services;
using DailyPlants.Services.Settings;

namespace DailyPlants.ViewModels;

/// <summary>
/// Shows every weight that may still be in pounds as it reads now and as it will read afterwards.
/// </summary>
public partial class WeightReviewViewModel : ObservableObject
{
    private readonly IWeightReview _review;
    private bool _updatingSelection;

    internal WeightReviewViewModel(
        IWeightReview review,
        IReadOnlyList<WeightEntry> weights,
        OldWeights oldWeights,
        bool useMetric)
    {
        _review = review;

        var suggested = PoundsGuess.Suggest(weights, oldWeights);
        Rows = weights
            .OrderByDescending(weight => weight.Date)
            .Select(weight => new WeightReviewRowViewModel(weight, useMetric, suggested.Contains(weight.Date)))
            .ToList();

        foreach (var row in Rows)
        {
            row.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(WeightReviewRowViewModel.IsSelected) && !_updatingSelection)
                {
                    UpdateSummary();
                }
            };
        }

        UpdateSummary();
    }

    public IReadOnlyList<WeightReviewRowViewModel> Rows { get; }

    /// <summary>Null while only some rows are selected.</summary>
    [ObservableProperty]
    public partial bool? AreAllSelected { get; set; }

    /// <summary>The button says what it is about to do, so an empty selection isn't a surprise.</summary>
    [ObservableProperty]
    public partial string ApplyText { get; private set; } = "";

    public Task ApplyAsync() =>
        _review.FinishWeightReviewAsync(Rows.Where(row => row.IsSelected).Select(row => row.Date).ToList());

    partial void OnAreAllSelectedChanged(bool? value)
    {
        if (_updatingSelection || value is not { } selectAll)
        {
            return;
        }

        _updatingSelection = true;
        foreach (var row in Rows)
        {
            row.IsSelected = selectAll;
        }

        _updatingSelection = false;
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        var selected = Rows.Count(row => row.IsSelected);

        _updatingSelection = true;
        AreAllSelected = selected == Rows.Count ? true : selected == 0 ? false : null;
        _updatingSelection = false;

        ApplyText = Localizer.GetString(selected == 0 ? "WeightReview_KeepAll" : "WeightReview_Correct");
    }
}

/// <summary>One weight, before and after.</summary>
public partial class WeightReviewRowViewModel : ObservableObject
{
    private readonly string _correctedText;

    internal WeightReviewRowViewModel(WeightEntry weight, bool useMetric, bool isSelected)
    {
        Date = weight.Date;
        DateText = weight.Date.ToString("d", CultureInfo.CurrentCulture);
        NowText = Format(weight.Weight, useMetric);
        _correctedText = Format(weight.Weight.DisplayToKilograms(useMetric: false), useMetric);
        IsSelected = isSelected;
    }

    public DateOnly Date { get; }

    public string DateText { get; }

    public string NowText { get; }

    public string AfterText => IsSelected ? _correctedText : NowText;

    public string AccessibleName =>
        $"{DateText}, {Localizer.GetString("WeightReview_Now")} {NowText}, {Localizer.GetString("WeightReview_After")} {AfterText}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AfterText))]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial bool IsSelected { get; set; }

    private static string Format(double kilograms, bool useMetric) =>
        $"{kilograms.KilogramsToDisplay(useMetric).ToString("F1", CultureInfo.CurrentCulture)} {(useMetric ? "kg" : "lb")}";
}
