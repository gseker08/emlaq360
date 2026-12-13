using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmlakCrm.Contracts;
using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.ViewModels;

public partial class CustomersViewModel(IApiClient api, ISessionStore sessions, INavigationService navigation)
    : ViewModelBase(sessions, navigation)
{
    public ObservableCollection<CustomerResponse> Customers { get; } = [];

    [ObservableProperty]
    public partial string? SearchText { get; set; }

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        var items = await api.GetCustomersAsync(SearchText);
        Customers.Clear();
        foreach (var item in items) Customers.Add(item);
    });
}
