using System.Globalization;
using EmlakCrm.Mobile.Services;
using EmlakCrm.Mobile.ViewModels;
using EmlakCrm.Mobile.Views;
using Microsoft.Extensions.Logging;

namespace EmlakCrm.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // Tarih ve para birimi biçimleri cihaz dilinden bağımsız olarak Türkçe.
        var tr = new CultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = tr;

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Platform servisleri (testte sahteleriyle değiştirilebilsin diye DI üzerinden).
        builder.Services.AddSingleton(Preferences.Default);
        builder.Services.AddSingleton(SecureStorage.Default);

        // API
        builder.Services.AddSingleton<IApiSettings, ApiSettings>();
        builder.Services.AddSingleton<ISessionStore, SessionStore>();
        builder.Services.AddTransient<AuthHeaderHandler>();
        builder.Services.AddHttpClient<IApiClient, ApiClient>(c => c.Timeout = TimeSpan.FromSeconds(30))
            .AddHttpMessageHandler<AuthHeaderHandler>();

        builder.Services.AddSingleton<INavigationService, ShellNavigationService>();
        builder.Services.AddSingleton<IContactService, ContactService>();

        // Shell ve sayfalar
        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddTransient<LoginPage>().AddTransient<LoginViewModel>();
        builder.Services.AddTransient<TodayPage>().AddTransient<TodayViewModel>();
        builder.Services.AddTransient<CustomersPage>().AddTransient<CustomersViewModel>();
        builder.Services.AddTransient<PropertiesPage>().AddTransient<PropertiesViewModel>();
        builder.Services.AddTransient<CustomerDetailPage>().AddTransient<CustomerDetailViewModel>();
        builder.Services.AddTransient<PropertyDetailPage>().AddTransient<PropertyDetailViewModel>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
