using System.Net;
using System.Text;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;
using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.Tests;

public class ApiClientTests
{
    private sealed class StubSettings : IApiSettings
    {
        public Uri BaseAddress { get; set; } = new("http://api.test/");
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public List<string> Bodies { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? "" : request.Content.ReadAsStringAsync(ct).GetAwaiter().GetResult());
            var response = respond(request);
            response.RequestMessage ??= request;
            return Task.FromResult(response);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode code, string json) =>
        new(code) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static (ApiClient Client, StubHandler Handler) Make(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        return (new ApiClient(new HttpClient(handler), new StubSettings()), handler);
    }

    [Fact]
    public async Task Login_posts_camelCase_and_reads_enums_as_text()
    {
        var (client, handler) = Make(_ => Json(HttpStatusCode.OK, """
            {"token":"t","expiresAt":"2030-01-01T00:00:00Z","userId":"11111111-1111-1111-1111-111111111111",
             "fullName":"Ayşe","officeId":"22222222-2222-2222-2222-222222222222","officeName":"Ofis","role":"Manager"}
            """));
        var auth = await client.LoginAsync(new LoginRequest("a@b.co", "pw"));

        Assert.Equal(UserRole.Manager, auth.Role);
        Assert.Equal("Ofis", auth.OfficeName);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("http://api.test/auth/login", request.RequestUri!.AbsoluteUri);
        Assert.Contains("\"email\":\"a@b.co\"", handler.Bodies[0]);
    }

    [Fact]
    public async Task Query_is_escaped_and_empty_values_are_dropped()
    {
        var (client, handler) = Make(_ => Json(HttpStatusCode.OK, "[]"));
        await client.GetCustomersAsync("ayşe & ali", null);
        Assert.Equal("http://api.test/customers?search=ay%C5%9Fe%20%26%20ali", handler.Requests[0].RequestUri!.AbsoluteUri);

        await client.GetCustomersAsync(null, null);
        Assert.Equal("http://api.test/customers", handler.Requests[1].RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task Server_message_is_surfaced()
    {
        var (client, _) = Make(_ => Json(HttpStatusCode.Conflict, """{"message":"Bu e-posta ile kayıtlı bir hesap var."}"""));
        var ex = await Assert.ThrowsAsync<ApiException>(() => client.RegisterAsync(new RegisterRequest("a@b.co", "12345678", "A B", null)));
        Assert.Equal("Bu e-posta ile kayıtlı bir hesap var.", ex.Message);
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task Validation_problem_details_show_first_error()
    {
        var (client, _) = Make(_ => Json(HttpStatusCode.BadRequest,
            """{"title":"One or more validation errors occurred.","errors":{"Email":["E-posta geçerli değil."]}}"""));
        var ex = await Assert.ThrowsAsync<ApiException>(() => client.LoginAsync(new LoginRequest("x", "y")));
        Assert.Equal("E-posta geçerli değil.", ex.Message);
    }

    [Fact]
    public async Task Unauthorized_with_token_means_session_expired()
    {
        var (client, _) = Make(_ => Json(HttpStatusCode.Unauthorized, ""));
        // Authorization başlığı AuthHeaderHandler'da eklenir; burada isteğe elle ekleyen bir sarmalayıcı kullanılır.
        var handler = new StubHandler(_ => Json(HttpStatusCode.Unauthorized, ""));
        var http = new HttpClient(new AddBearer(handler));
        var ex = await Assert.ThrowsAsync<ApiException>(() => new ApiClient(http, new StubSettings()).GetTodayAsync());
        Assert.True(ex.IsUnauthorized);
        Assert.Contains("süresi doldu", ex.Message);

        var (anonymous, _) = Make(_ => Json(HttpStatusCode.Unauthorized, ""));
        var login = await Assert.ThrowsAsync<ApiException>(() => anonymous.LoginAsync(new LoginRequest("a@b.co", "yanlis")));
        Assert.Equal("Giriş bilgileri hatalı.", login.Message);
    }

    [Fact]
    public async Task Network_failure_becomes_friendly_message()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException("boom"));
        var client = new ApiClient(new HttpClient(handler), new StubSettings());
        var ex = await Assert.ThrowsAsync<ApiException>(() => client.GetTodayAsync());
        Assert.Null(ex.StatusCode);
        Assert.Contains("api.test", ex.Message);
    }

    [Fact]
    public async Task Photo_bytes_are_fetched_with_relative_url()
    {
        var (client, handler) = Make(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) });
        var bytes = await client.GetPhotoBytesAsync(new PhotoResponse(Guid.NewGuid(), "/properties/abc/photos/def", "image/jpeg", 3, 0));
        Assert.Equal(new byte[] { 1, 2, 3 }, bytes);
        Assert.Equal("http://api.test/properties/abc/photos/def", handler.Requests[0].RequestUri!.AbsoluteUri);
    }

    private sealed class AddBearer(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            request.Headers.Authorization = new("Bearer", "x");
            return base.SendAsync(request, ct);
        }
    }
}
