using System.Net.Http.Headers;

namespace EmlakCrm.Mobile.Services;

/// <summary>Oturum varsa her isteğe <c>Authorization: Bearer</c> başlığını ekler.</summary>
public class AuthHeaderHandler(ISessionStore sessions) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var session = await sessions.LoadAsync();
        if (session is { IsValid: true })
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        return await base.SendAsync(request, ct);
    }
}
