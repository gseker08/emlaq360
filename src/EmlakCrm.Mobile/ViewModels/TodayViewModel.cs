using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmlakCrm.Contracts;
using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.ViewModels;

/// <summary>Günün özeti: geciken ve bugünkü takipler, bugünkü gösterimler, yeni eşleşmeler.</summary>
public partial class TodayViewModel(IApiClient api, ISessionStore sessions, INavigationService navigation)
    : ViewModelBase(sessions, navigation)
{
    [ObservableProperty]
    public partial string Greeting { get; set; } = string.Empty;

    [ObservableProperty]
    public partial TodayResponse? Today { get; set; }

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        Greeting = Sessions.Current is { } s ? $"Merhaba, {s.FullName}" : "Merhaba";
        Today = await api.GetTodayAsync();
    });

    [RelayCommand]
    private async Task LogoutAsync()
    {
        Sessions.Clear();
        await Navigation.GoToAsync(Routes.Login);
    }
}
