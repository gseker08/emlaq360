namespace EmlakCrm.Mobile.Services;

/// <summary>Arama ve WhatsApp açma. Platform çağrıları bu arayüzün arkasındadır.</summary>
public interface IContactService
{
    /// <summary>Telefon uygulamasında numarayı açar; tanınmayan numarada false döner.</summary>
    bool Call(string? phone);

    /// <summary>Verilen metin hazır yazılmış olarak WhatsApp sohbetini açar; false dönerse açılamadı.</summary>
    Task<bool> OpenWhatsAppAsync(string? phone, string? text = null);
}

public class ContactService : IContactService
{
    public bool Call(string? phone)
    {
        var number = PhoneNumber.ToInternational(phone);
        if (number is null || !PhoneDialer.Default.IsSupported) return false;
        PhoneDialer.Default.Open("+" + number);
        return true;
    }

    public async Task<bool> OpenWhatsAppAsync(string? phone, string? text = null)
    {
        var url = PhoneNumber.WhatsAppUrl(phone, text);
        return url is not null && await Launcher.Default.TryOpenAsync(new Uri(url));
    }
}
