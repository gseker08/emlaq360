using CommunityToolkit.Mvvm.ComponentModel;
using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.ViewModels;

/// <summary>
/// Ortak meşgul/hata durumu. API çağrıları <see cref="RunAsync"/> içinden yapılır:
/// hata mesajı ekranda gösterilir, 401 gelirse oturum kapatılıp giriş ekranına dönülür.
/// </summary>
public abstract partial class ViewModelBase(ISessionStore sessions, INavigationService navigation) : ObservableObject
{
    protected ISessionStore Sessions { get; } = sessions;
    protected INavigationService Navigation { get; } = navigation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    public partial bool IsBusy { get; set; }

    public bool IsNotBusy => !IsBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; set; }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <remarks>
    /// Burada <see cref="IsBusy"/> ile erken çıkış yapılmaz: RefreshView çekildiğinde IsBusy'yi kendisi true yapar.
    /// Aynı komutun üst üste çalışmasını [RelayCommand] zaten engeller.
    /// </remarks>
    protected async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            await action();
        }
        catch (ApiException ex) when (ex.IsUnauthorized && Sessions.Current is not null)
        {
            Sessions.Clear();
            await Navigation.GoToAsync(Routes.Login);
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
