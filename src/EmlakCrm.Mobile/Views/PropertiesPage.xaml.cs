using EmlakCrm.Mobile.ViewModels;

namespace EmlakCrm.Mobile.Views;

public partial class PropertiesPage : ContentPage
{
    private readonly PropertiesViewModel _viewModel;

    public PropertiesPage(PropertiesViewModel viewModel)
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
