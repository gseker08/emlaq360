namespace EmlakCrm.Mobile.Services;

/// <summary>ViewModel'lerin Shell'e doğrudan bağlanmaması için gezinme soyutlaması.</summary>
public interface INavigationService
{
    Task GoToAsync(string route, IDictionary<string, object>? parameters = null);
}

public class ShellNavigationService : INavigationService
{
    public Task GoToAsync(string route, IDictionary<string, object>? parameters = null) =>
        parameters is null ? Shell.Current.GoToAsync(route) : Shell.Current.GoToAsync(route, parameters);
}
