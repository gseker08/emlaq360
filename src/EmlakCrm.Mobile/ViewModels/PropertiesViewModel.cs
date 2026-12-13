using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using EmlakCrm.Contracts;
using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.ViewModels;

public partial class PropertiesViewModel(IApiClient api, ISessionStore sessions, INavigationService navigation)
    : ViewModelBase(sessions, navigation)
{
    public ObservableCollection<PropertyResponse> Properties { get; } = [];

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        var items = await api.GetPropertiesAsync();
        Properties.Clear();
        foreach (var item in items) Properties.Add(item);
    });
}
