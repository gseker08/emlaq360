using EmlakCrm.Mobile.ViewModels;

namespace EmlakCrm.Mobile.Views;

public partial class PropertyDetailPage : ContentPage
{
    private readonly PropertyDetailViewModel _viewModel;

    public PropertyDetailPage(PropertyDetailViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.LoadCommand.Execute(null);
    }
}
