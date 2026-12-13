using System.Net;

namespace EmlakCrm.Mobile.Services;

/// <summary>API'nin başarısız yanıtı. <see cref="Exception.Message"/> kullanıcıya gösterilebilir Türkçe metindir.</summary>
public class ApiException(HttpStatusCode? statusCode, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public HttpStatusCode? StatusCode { get; } = statusCode;
    public bool IsUnauthorized => StatusCode == HttpStatusCode.Unauthorized;
}
