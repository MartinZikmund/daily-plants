using DailyPlants.ViewModels;

namespace DailyPlants.Views;

public sealed partial class WeightReviewDialog : ContentDialog
{
    public WeightReviewDialog(WeightReviewViewModel viewModel)
    {
        ViewModel = viewModel;
        this.InitializeComponent();
    }

    public WeightReviewViewModel ViewModel { get; }
}
