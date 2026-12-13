using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmlakCrm.Contracts;
using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.ViewModels;

public partial class LoginViewModel(
    IApiClient api, IApiSettings settings, ISessionStore sessions, INavigationService navigation)
    : ViewModelBase(sessions, navigation)
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoginCommand))]
    public partial string Email { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoginCommand))]
    public partial string Password { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ServerAddress { get; set; } = string.Empty;

    /// <summary>Kayıtlı ve geçerli bir oturum varsa giriş ekranını atlar.</summary>
    [RelayCommand]
    private async Task AppearingAsync()
    {
        ServerAddress = settings.BaseAddress.ToString();
        var session = await Sessions.LoadAsync();
        if (session is { IsValid: true })
            await Navigation.GoToAsync(Routes.Today);
    }

    private bool CanLogin() => !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrEmpty(Password);

    [RelayCommand(CanExecute = nameof(CanLogin))]
    private Task LoginAsync() => RunAsync(async () =>
    {
        if (!Uri.TryCreate(ServerAddress.Trim(), UriKind.Absolute, out var server) ||
            server.Scheme is not ("http" or "https"))
        {
            ErrorMessage = "Sunucu adresi geçersiz. Örnek: http://10.0.2.2:5167";
            return;
        }
        settings.BaseAddress = server;

        var auth = await api.LoginAsync(new LoginRequest(Email.Trim(), Password));
        await Sessions.SaveAsync(new Session(auth.Token, auth.ExpiresAt.ToUniversalTime(), auth.UserId, auth.FullName));
        Password = string.Empty;
        await Navigation.GoToAsync(Routes.Today);
    });
}
