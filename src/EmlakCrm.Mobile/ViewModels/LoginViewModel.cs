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
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial string Email { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial string Password { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ServerAddress { get; set; } = string.Empty;

    // Kayıt alanları
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial string FullName { get; set; } = string.Empty;

    /// <summary>Davet kodu girilirse danışman olarak mevcut ofise katılır, girilmezse yeni ofis kurulur.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowOfficeName))]
    public partial string InviteCode { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string OfficeName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoginMode), nameof(ShowOfficeName), nameof(SubmitText), nameof(SwitchText))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial bool IsRegisterMode { get; set; }

    public bool IsLoginMode => !IsRegisterMode;
    public bool ShowOfficeName => IsRegisterMode && string.IsNullOrWhiteSpace(InviteCode);
    public string SubmitText => IsRegisterMode ? "Kayıt ol" : "Giriş yap";
    public string SwitchText => IsRegisterMode ? "Hesabınız var mı? Giriş yapın" : "Hesabınız yok mu? Kayıt olun";

    [RelayCommand]
    private void ToggleMode()
    {
        IsRegisterMode = !IsRegisterMode;
        ErrorMessage = null;
    }

    /// <summary>Kayıtlı ve geçerli bir oturum varsa giriş ekranını atlar.</summary>
    [RelayCommand]
    private async Task AppearingAsync()
    {
        ServerAddress = settings.BaseAddress.ToString();
        var session = await Sessions.LoadAsync();
        if (session is { IsValid: true })
            await Navigation.GoToAsync(Routes.Today);
    }

    private bool CanSubmit() =>
        !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrEmpty(Password)
        && (!IsRegisterMode || !string.IsNullOrWhiteSpace(FullName));

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private Task SubmitAsync() => RunAsync(async () =>
    {
        if (!Uri.TryCreate(ServerAddress.Trim(), UriKind.Absolute, out var server) ||
            server.Scheme is not ("http" or "https"))
        {
            ErrorMessage = "Sunucu adresi geçersiz. Örnek: http://10.0.2.2:5167";
            return;
        }
        if (IsRegisterMode && Password.Length < 8)
        {
            ErrorMessage = "Şifre en az 8 karakter olmalı.";
            return;
        }
        settings.BaseAddress = server;

        var email = Email.Trim();
        var auth = IsRegisterMode
            ? await api.RegisterAsync(new RegisterRequest(
                email, Password, FullName.Trim(), null,
                ShowOfficeName && !string.IsNullOrWhiteSpace(OfficeName) ? OfficeName.Trim() : null,
                string.IsNullOrWhiteSpace(InviteCode) ? null : InviteCode.Trim()))
            : await api.LoginAsync(new LoginRequest(email, Password));

        await Sessions.SaveAsync(new Session(
            auth.Token, auth.ExpiresAt.ToUniversalTime(), auth.UserId, auth.FullName,
            auth.OfficeId, auth.OfficeName, auth.Role));
        Password = string.Empty;
        await Navigation.GoToAsync(Routes.Today);
    });
}
