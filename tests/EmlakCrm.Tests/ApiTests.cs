using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmlakCrm.Api.Contracts;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmlakCrm.Tests;

public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "emlakcrm-tests-" + Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseEnvironment("Development");
        builder.UseSetting("Storage:Root", StorageRoot);
        builder.ConfigureServices(services =>
        {
            foreach (var d in services.Where(s => s.ServiceType == typeof(DbContextOptions<AppDbContext>)).ToList())
                services.Remove(d);
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(_connection));
            using var scope = services.BuildServiceProvider().CreateScope();
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _connection.Dispose();
        if (Directory.Exists(StorageRoot)) Directory.Delete(StorageRoot, recursive: true);
    }
}

public abstract class ApiTestBase(ApiFactory factory)
{
    protected readonly ApiFactory Factory = factory;

    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected async Task<HttpClient> NewUserClient()
    {
        var client = Factory.CreateClient();
        var res = await client.PostAsJsonAsync("/auth/register",
            new RegisterRequest($"{Guid.NewGuid():N}@test.local", "Sifre12345", "Test Danışman", null));
        res.EnsureSuccessStatusCode();
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    protected static CustomerRequest Buyer(string name = "Ayşe Yılmaz") =>
        new(name, "05551112233", CustomerType.Buyer, CustomerStatus.Active, "Sahibinden", true);

    protected static NeedRequest KadikoyNeed() =>
        new(ListingType.Sale, PropertyType.Apartment, "İstanbul", "Kadıköy", null, 5_000_000, 3, 100, null);

    protected static PropertyRequest KadikoyFlat(decimal price = 4_800_000, PropertyStatus status = PropertyStatus.Active) =>
        new("Moda'da 3+1", ListingType.Sale, PropertyType.Apartment, "İstanbul", "Kadıköy", null, price, 3, 120, null, status, null);

    protected static async Task<T> Read<T>(HttpResponseMessage res)
    {
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }
}

public class ApiTests(ApiFactory factory) : ApiTestBase(factory), IClassFixture<ApiFactory>
{

    [Fact]
    public async Task Endpoints_require_authentication()
    {
        var res = await Factory.CreateClient().GetAsync("/customers");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Login_works_and_rejects_wrong_password()
    {
        var client = Factory.CreateClient();
        var email = $"{Guid.NewGuid():N}@test.local";
        (await client.PostAsJsonAsync("/auth/register", new RegisterRequest(email, "Sifre12345", "A B", null))).EnsureSuccessStatusCode();

        var dup = await client.PostAsJsonAsync("/auth/register", new RegisterRequest(email.ToUpperInvariant(), "Sifre12345", "A B", null));
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        var bad = await client.PostAsJsonAsync("/auth/login", new LoginRequest(email, "yanlis-sifre"));
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);

        var ok = await client.PostAsJsonAsync("/auth/login", new LoginRequest(email, "Sifre12345"));
        Assert.False(string.IsNullOrEmpty((await Read<AuthResponse>(ok)).Token));
    }

    [Fact]
    public async Task New_property_matches_existing_need_and_shows_on_today()
    {
        var client = await NewUserClient();
        var customer = await Read<CustomerResponse>(await client.PostAsJsonAsync("/customers", Buyer(), Json));
        Assert.NotNull(customer.KvkkConsentDate);
        await Read<NeedResponse>(await client.PutAsJsonAsync($"/customers/{customer.Id}/need", KadikoyNeed(), Json));

        var property = await Read<PropertyResponse>(await client.PostAsJsonAsync("/properties", KadikoyFlat(), Json));

        var matches = await Read<List<MatchResponse>>(await client.GetAsync($"/properties/{property.Id}/matches"));
        var match = Assert.Single(matches);
        Assert.Equal(100, match.Score);
        Assert.Equal(customer.Id, match.CustomerId);

        var today = await Read<TodayResponse>(await client.GetAsync("/today"));
        Assert.Single(today.NewMatches);
    }

    [Fact]
    public async Task New_need_matches_existing_property_and_updates_remove_stale_matches()
    {
        var client = await NewUserClient();
        var property = await Read<PropertyResponse>(await client.PostAsJsonAsync("/properties", KadikoyFlat(), Json));
        var customer = await Read<CustomerResponse>(await client.PostAsJsonAsync("/customers", Buyer(), Json));
        await Read<NeedResponse>(await client.PutAsJsonAsync($"/customers/{customer.Id}/need", KadikoyNeed(), Json));

        Assert.Single(await Read<List<MatchResponse>>(await client.GetAsync($"/customers/{customer.Id}/matches")));

        // Fiyat bütçenin çok üstüne çıkınca ve ilçe aynı kalınca puan 65: hâlâ eşleşme.
        await Read<PropertyResponse>(await client.PutAsJsonAsync($"/properties/{property.Id}", KadikoyFlat(price: 9_000_000), Json));
        var afterPrice = await Read<List<MatchResponse>>(await client.GetAsync($"/customers/{customer.Id}/matches"));
        Assert.Equal(65, Assert.Single(afterPrice).Score);

        // Satılan portföy eşleşmelerden düşer.
        await Read<PropertyResponse>(await client.PutAsJsonAsync($"/properties/{property.Id}", KadikoyFlat(status: PropertyStatus.Sold), Json));
        Assert.Empty(await Read<List<MatchResponse>>(await client.GetAsync($"/customers/{customer.Id}/matches")));
    }

    [Fact]
    public async Task Users_cannot_see_or_match_each_others_data()
    {
        var a = await NewUserClient();
        var b = await NewUserClient();
        var customer = await Read<CustomerResponse>(await a.PostAsJsonAsync("/customers", Buyer(), Json));
        await Read<NeedResponse>(await a.PutAsJsonAsync($"/customers/{customer.Id}/need", KadikoyNeed(), Json));

        var bProperty = await Read<PropertyResponse>(await b.PostAsJsonAsync("/properties", KadikoyFlat(), Json));

        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/customers/{customer.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"/customers/{customer.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsJsonAsync($"/customers/{customer.Id}/notes", new NoteRequest("x"))).StatusCode);
        Assert.Empty(await Read<List<CustomerResponse>>(await b.GetAsync("/customers")));
        Assert.Empty(await Read<List<MatchResponse>>(await b.GetAsync($"/properties/{bProperty.Id}/matches")));
        Assert.Empty(await Read<List<MatchResponse>>(await a.GetAsync($"/customers/{customer.Id}/matches")));

        var foreignOwner = KadikoyFlat() with { OwnerCustomerId = customer.Id };
        Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsJsonAsync("/properties", foreignOwner, Json)).StatusCode);
    }

    [Fact]
    public async Task Follow_ups_appear_on_today_until_done()
    {
        var client = await NewUserClient();
        var customer = await Read<CustomerResponse>(await client.PostAsJsonAsync("/customers", Buyer(), Json));
        var overdue = await Read<FollowUpResponse>(await client.PostAsJsonAsync($"/customers/{customer.Id}/followups",
            new FollowUpRequest(DateTimeOffset.UtcNow.AddDays(-2), "Geri ara")));
        await Read<FollowUpResponse>(await client.PostAsJsonAsync($"/customers/{customer.Id}/followups",
            new FollowUpRequest(DateTimeOffset.UtcNow.AddDays(5), "Sonraki hafta")));

        var today = await Read<TodayResponse>(await client.GetAsync("/today"));
        Assert.Equal(overdue.Id, Assert.Single(today.OverdueFollowUps).Id);
        Assert.Empty(today.TodayFollowUps);

        (await client.PostAsync($"/customers/{customer.Id}/followups/{overdue.Id}/done", null)).EnsureSuccessStatusCode();
        Assert.Empty((await Read<TodayResponse>(await client.GetAsync("/today"))).OverdueFollowUps);
    }

    [Fact]
    public async Task Deleting_customer_removes_their_data()
    {
        var client = await NewUserClient();
        var customer = await Read<CustomerResponse>(await client.PostAsJsonAsync("/customers", Buyer(), Json));
        await Read<NeedResponse>(await client.PutAsJsonAsync($"/customers/{customer.Id}/need", KadikoyNeed(), Json));
        var property = await Read<PropertyResponse>(await client.PostAsJsonAsync("/properties", KadikoyFlat(), Json));
        await client.PostAsJsonAsync($"/customers/{customer.Id}/notes", new NoteRequest("Not"));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/customers/{customer.Id}")).StatusCode);
        Assert.Empty(await Read<List<MatchResponse>>(await client.GetAsync($"/properties/{property.Id}/matches")));

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Notes.AnyAsync(n => n.CustomerId == customer.Id));
        Assert.False(await db.CustomerNeeds.AnyAsync(n => n.CustomerId == customer.Id));
    }

    [Fact]
    public async Task Invalid_input_is_rejected()
    {
        var client = await NewUserClient();
        var noName = await client.PostAsJsonAsync("/customers", Buyer(name: ""), Json);
        Assert.Equal(HttpStatusCode.BadRequest, noName.StatusCode);

        var customer = await Read<CustomerResponse>(await client.PostAsJsonAsync("/customers", Buyer(), Json));
        var badRange = KadikoyNeed() with { MinPrice = 6_000_000 };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/customers/{customer.Id}/need", badRange, Json)).StatusCode);
    }
}
