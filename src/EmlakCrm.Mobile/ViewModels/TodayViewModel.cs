using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmlakCrm.Contracts;
using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.ViewModels;

/// <summary>Bugün: kimi neden arayacağın, bugünkü gösterimler ve yeni eşleşmeler.</summary>
public partial class TodayViewModel(
    IApiClient api, IContactService contact, ISessionStore sessions, INavigationService navigation)
    : ViewModelBase(sessions, navigation)
{
    public ObservableCollection<TodayActionResponse> Actions { get; } = [];
    public ObservableCollection<ViewingResponse> Viewings { get; } = [];

    [ObservableProperty]
    public partial string Greeting { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OverdueText), nameof(ExpiringText), nameof(ViewingText))]
    public partial TodayResponse? Today { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool HasLoaded { get; set; }

    public string ViewingText => (Today?.TodayViewings.Count ?? 0).ToString();
    public string OverdueText => (Today?.OverdueFollowUps.Count ?? 0).ToString();
    public string ExpiringText => (Today?.ExpiringAuthorizations.Count ?? 0).ToString();

    /// <summary>Yüklendi ve ne gösterim ne de aranacak kimse var.</summary>
    public bool IsEmpty => HasLoaded && Actions.Count == 0 && Viewings.Count == 0;

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        Greeting = Sessions.Current is { } s ? $"Merhaba, {s.FullName}" : "Merhaba";
        var today = await api.GetTodayAsync();
        Replace(Actions, today.Actions);
        Replace(Viewings, today.TodayViewings);
        Today = today;
        HasLoaded = true;
        OnPropertyChanged(nameof(IsEmpty));
    });

    [RelayCommand]
    private async Task CallAsync(TodayActionResponse action)
    {
        if (!contact.Call(action.Phone)) ErrorMessage = "Bu kişinin geçerli bir telefon numarası yok.";
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task WhatsAppAsync(TodayActionResponse action)
    {
        if (!await contact.OpenWhatsAppAsync(action.Phone)) ErrorMessage = "WhatsApp açılamadı.";
    }

    [RelayCommand]
    private async Task OpenActionAsync(TodayActionResponse action)
    {
        if (action.CustomerId is { } customerId) await Navigation.GoToAsync(Routes.Customer(customerId));
        else if (action.PropertyId is { } propertyId) await Navigation.GoToAsync(Routes.Property(propertyId));
    }

    [RelayCommand]
    private async Task OpenViewingAsync(ViewingResponse viewing) =>
        await Navigation.GoToAsync(Routes.Customer(viewing.CustomerId));

    [RelayCommand]
    private async Task LogoutAsync()
    {
        Sessions.Clear();
        await Navigation.GoToAsync(Routes.Login);
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items) target.Add(item);
    }
}
