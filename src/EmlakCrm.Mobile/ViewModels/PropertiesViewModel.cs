using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmlakCrm.Contracts;
using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.ViewModels;

public partial class PropertiesViewModel(IApiClient api, ISessionStore sessions, INavigationService navigation)
    : ViewModelBase(sessions, navigation)
{
    public ObservableCollection<PropertyResponse> Properties { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool HasLoaded { get; set; }

    public bool IsEmpty => HasLoaded && Properties.Count == 0;

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        var items = await api.GetPropertiesAsync();
        Properties.Clear();
        foreach (var item in items) Properties.Add(item);
        HasLoaded = true;
        OnPropertyChanged(nameof(IsEmpty));
    });

    [RelayCommand]
    private async Task OpenAsync(PropertyResponse property) =>
        await Navigation.GoToAsync(Routes.Property(property.Id));
}
