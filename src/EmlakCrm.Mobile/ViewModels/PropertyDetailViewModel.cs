using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;
using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.ViewModels;

[QueryProperty(nameof(PropertyId), "id")]
public partial class PropertyDetailViewModel(
    IApiClient api, IContactService contact, ISessionStore sessions, INavigationService navigation)
    : ViewModelBase(sessions, navigation)
{
    public ObservableCollection<MatchResponse> Matches { get; } = [];

    [ObservableProperty]
    public partial string PropertyId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AuthorizationText), nameof(EidsText), nameof(NeedsAttention), nameof(CannotShare))]
    public partial PropertyResponse? Property { get; set; }

    [ObservableProperty]
    public partial ImageSource? CoverImage { get; set; }

    public bool CannotShare => Property is { CanShare: false };

    public string EidsText => Property?.EidsStatus switch
    {
        EidsStatus.Approved => "e-Devlet onayı: Verildi",
        EidsStatus.Pending => "e-Devlet onayı: Bekliyor",
        _ => "e-Devlet onayı: Yok",
    };

    public string AuthorizationText
    {
        get
        {
            if (Property?.AuthorizationEndDate is not { } end) return "Yetki bitişi: girilmemiş";
            var days = end.DayNumber - DateOnly.FromDateTime(DateTime.Today).DayNumber;
            var when = days switch { < 0 => $"{-days} gün önce bitti", 0 => "bugün bitiyor", _ => $"{days} gün kaldı" };
            return $"Yetki bitişi: {end:d MMMM yyyy} ({when})";
        }
    }

    /// <summary>Satılık portföyde onay eksik ya da yetki süresi bitmişse kullanıcıyı uyarır.</summary>
    public bool NeedsAttention => Property is { ListingType: ListingType.Sale, CanShare: false };

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        if (!Guid.TryParse(PropertyId, out var id)) { ErrorMessage = "Portföy bulunamadı."; return; }
        var property = api.GetPropertyAsync(id);
        var matches = api.GetPropertyMatchesAsync(id);
        var photos = api.GetPhotosAsync(id);
        await Task.WhenAll(property, matches, photos);

        Property = property.Result;
        Matches.Clear();
        foreach (var m in matches.Result) Matches.Add(m);

        if (photos.Result.OrderBy(p => p.SortOrder).FirstOrDefault() is { } cover)
        {
            var bytes = await api.GetPhotoBytesAsync(cover);
            CoverImage = ImageSource.FromStream(() => new MemoryStream(bytes));
        }
    });

    [RelayCommand]
    private async Task ShareAsync()
    {
        if (Property is not { } p) return;
        if (!p.CanShare)
        {
            ErrorMessage = "EİDS onayı veya yetki eksik olduğu için bu portföy paylaşılamaz.";
            return;
        }
        await Share.Default.RequestAsync(new ShareTextRequest
        {
            Title = p.Title,
            Text = $"{p.Title} · {p.District} · {p.Price:N0} ₺"
        });
    }

    [RelayCommand]
    private async Task OpenMatchAsync(MatchResponse match) =>
        await Navigation.GoToAsync(Routes.Customer(match.CustomerId));

    [RelayCommand]
    private async Task CallMatchAsync(MatchResponse match)
    {
        if (!contact.Call(match.CustomerPhone)) ErrorMessage = "Geçerli bir telefon numarası yok.";
        await Task.CompletedTask;
    }
}
