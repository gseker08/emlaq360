using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;
using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.ViewModels;

[QueryProperty(nameof(CustomerId), "id")]
public partial class CustomerDetailViewModel(
    IApiClient api, IContactService contact, ISessionStore sessions, INavigationService navigation)
    : ViewModelBase(sessions, navigation)
{
    public ObservableCollection<MatchResponse> Matches { get; } = [];
    public ObservableCollection<NoteResponse> Notes { get; } = [];

    [ObservableProperty]
    public partial string CustomerId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedSummary), nameof(HasNeed))]
    public partial CustomerResponse? Customer { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddNoteCommand))]
    public partial string NewNote { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddFollowUpCommand))]
    public partial string NewFollowUpText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial DateTime NewFollowUpDate { get; set; } = DateTime.Today.AddDays(1);

    public bool HasNeed => Customer?.Need is not null;

    /// <summary>"Satılık Daire · Kadıköy · en çok 5.000.000 ₺ · en az 3 oda"</summary>
    public string NeedSummary => Customer?.Need is { } n ? Summarize(n) : "Talep girilmemiş";

    public static string Summarize(NeedResponse n)
    {
        var parts = new List<string>
        {
            $"{(n.ListingType == ListingType.Sale ? "Satılık" : "Kiralık")} {Label(n.PropertyType)}"
        };
        var place = string.Join(", ", new[] { n.District, n.City }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (place.Length > 0) parts.Add(place);
        if (n.MinPrice is not null || n.MaxPrice is not null)
            parts.Add(n.MinPrice is not null && n.MaxPrice is not null
                ? $"{n.MinPrice:N0}–{n.MaxPrice:N0} ₺"
                : n.MaxPrice is not null ? $"en çok {n.MaxPrice:N0} ₺" : $"en az {n.MinPrice:N0} ₺");
        if (n.MinRooms is not null) parts.Add($"en az {n.MinRooms} oda");
        if (n.MinArea is not null || n.MaxArea is not null)
            parts.Add(n.MinArea is not null && n.MaxArea is not null
                ? $"{n.MinArea}–{n.MaxArea} m²"
                : n.MinArea is not null ? $"en az {n.MinArea} m²" : $"en çok {n.MaxArea} m²");
        return string.Join(" · ", parts);
    }

    private static string Label(PropertyType t) => Converters.EnumDisplayConverter.ToDisplay(t);

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        if (!Guid.TryParse(CustomerId, out var id)) { ErrorMessage = "Müşteri bulunamadı."; return; }
        var customer = api.GetCustomerAsync(id);
        var matches = api.GetCustomerMatchesAsync(id);
        var notes = api.GetNotesAsync(id);
        await Task.WhenAll(customer, matches, notes);

        Customer = customer.Result;
        Matches.Clear();
        foreach (var m in matches.Result) Matches.Add(m);
        Notes.Clear();
        foreach (var n in notes.Result) Notes.Add(n);
    });

    [RelayCommand]
    private void Call()
    {
        if (!contact.Call(Customer?.Phone)) ErrorMessage = "Geçerli bir telefon numarası yok.";
    }

    [RelayCommand]
    private async Task WhatsAppAsync()
    {
        if (!await contact.OpenWhatsAppAsync(Customer?.Phone)) ErrorMessage = "WhatsApp açılamadı.";
    }

    /// <summary>
    /// Eşleşen portföyü müşteriye WhatsApp ile önerir. Satılık portföyün EİDS onayı ve geçerli yetkisi
    /// yoksa paylaşım yapılmaz (ilan yetkisiz paylaşılamaz).
    /// </summary>
    [RelayCommand]
    private async Task SendMatchAsync(MatchResponse match)
    {
        if (!match.PropertyCanShare)
        {
            ErrorMessage = "Bu portföyün EİDS onayı veya yetkisi eksik; müşteriye gönderilemez.";
            return;
        }
        var text = $"Merhaba {Customer?.FullName}, aradığınız kriterlere uygun bir portföyümüz var: " +
                   $"{match.PropertyTitle} ({match.PropertyDistrict}), {match.PropertyPrice:N0} ₺.";
        if (!await contact.OpenWhatsAppAsync(Customer?.Phone, text)) ErrorMessage = "WhatsApp açılamadı.";
    }

    [RelayCommand]
    private async Task OpenMatchAsync(MatchResponse match) =>
        await Navigation.GoToAsync(Routes.Property(match.PropertyId));

    private bool CanAddNote() => !string.IsNullOrWhiteSpace(NewNote);

    [RelayCommand(CanExecute = nameof(CanAddNote))]
    private Task AddNoteAsync() => RunAsync(async () =>
    {
        var note = await api.AddNoteAsync(Guid.Parse(CustomerId), NewNote.Trim());
        Notes.Insert(0, note);
        NewNote = string.Empty;
    });

    private bool CanAddFollowUp() => !string.IsNullOrWhiteSpace(NewFollowUpText);

    [RelayCommand(CanExecute = nameof(CanAddFollowUp))]
    private Task AddFollowUpAsync() => RunAsync(async () =>
    {
        // Seçilen gün cihazın yerel saatinde sabah 09:00 sayılır.
        var due = new DateTimeOffset(NewFollowUpDate.Date.AddHours(9), TimeZoneInfo.Local.GetUtcOffset(NewFollowUpDate.Date));
        await api.AddFollowUpAsync(Guid.Parse(CustomerId), due, NewFollowUpText.Trim());
        NewFollowUpText = string.Empty;
    });
}
