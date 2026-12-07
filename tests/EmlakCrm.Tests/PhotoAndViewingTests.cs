using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EmlakCrm.Api.Contracts;
using EmlakCrm.Contracts;
using EmlakCrm.Api.Controllers;
using EmlakCrm.Domain;

namespace EmlakCrm.Tests;

public class PhotoAndViewingTests(ApiFactory factory) : ApiTestBase(factory), IClassFixture<ApiFactory>
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1, 1, 2, 3, 4];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 1, 2, 3];

    private static MultipartFormDataContent FileForm(byte[] bytes, string name = "foto.jpg", string contentType = "image/jpeg")
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { content, "file", name } };
    }

    private async Task<PropertyResponse> NewProperty(HttpClient client) =>
        await Read<PropertyResponse>(await client.PostAsJsonAsync("/properties", KadikoyFlat(), Json));

    private int StoredFileCount() =>
        Directory.Exists(Factory.StorageRoot) ? Directory.GetFiles(Factory.StorageRoot, "*", SearchOption.AllDirectories).Length : 0;

    [Fact]
    public async Task Photo_upload_download_reorder_delete()
    {
        var client = await NewUserClient();
        var property = await NewProperty(client);
        var url = $"/properties/{property.Id}/photos";

        var first = await Read<PhotoResponse>(await client.PostAsync(url, FileForm(Jpeg)));
        var second = await Read<PhotoResponse>(await client.PostAsync(url, FileForm(Png, "a.png", "image/png")));
        Assert.Equal("image/jpeg", first.ContentType);
        Assert.Equal("image/png", second.ContentType);
        Assert.Equal([0, 1], new[] { first.SortOrder, second.SortOrder });

        var download = await client.GetAsync(first.Url);
        Assert.Equal("image/jpeg", download.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Jpeg, await download.Content.ReadAsByteArrayAsync());

        var reordered = await Read<List<PhotoResponse>>(await client.PutAsJsonAsync($"{url}/order", new PhotoOrderRequest([second.Id, first.Id])));
        Assert.Equal(second.Id, reordered[0].Id);
        var incomplete = await client.PutAsJsonAsync($"{url}/order", new PhotoOrderRequest([second.Id]));
        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(first.Url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(first.Url)).StatusCode);
        Assert.Equal(second.Id, Assert.Single(await Read<List<PhotoResponse>>(await client.GetAsync(url))).Id);
    }

    [Fact]
    public async Task Photo_type_is_decided_by_content_not_by_declared_type()
    {
        var client = await NewUserClient();
        var property = await NewProperty(client);
        var url = $"/properties/{property.Id}/photos";

        var html = "<html><script>alert(1)</script></html>"u8.ToArray();
        var fake = await client.PostAsync(url, FileForm(html, "foto.jpg", "image/jpeg"));
        Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);

        // İçerik PNG ise, istemci başka tür bildirse ve adında yol olsa da PNG olarak saklanır.
        var photo = await Read<PhotoResponse>(await client.PostAsync(url, FileForm(Png, "../../evil.html", "text/html")));
        Assert.Equal("image/png", photo.ContentType);
        Assert.Equal("image/png", (await client.GetAsync(photo.Url)).Content.Headers.ContentType!.MediaType);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(url, FileForm([]))).StatusCode);
    }

    [Fact]
    public async Task Photo_size_and_count_limits_are_enforced()
    {
        var client = await NewUserClient();
        var property = await NewProperty(client);
        var url = $"/properties/{property.Id}/photos";

        var big = new byte[PropertyPhotosController.MaxFileSize + 1];
        Jpeg.CopyTo(big, 0);
        var tooBig = await client.PostAsync(url, FileForm(big));
        Assert.Contains(tooBig.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.RequestEntityTooLarge });

        for (var i = 0; i < PropertyPhotosController.MaxPhotosPerProperty; i++)
            (await client.PostAsync(url, FileForm(Jpeg))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(url, FileForm(Jpeg))).StatusCode);
    }

    [Fact]
    public async Task Photos_are_private_to_their_owner_and_removed_with_the_property()
    {
        var owner = await NewUserClient();
        var other = await NewUserClient();
        var property = await NewProperty(owner);
        var url = $"/properties/{property.Id}/photos";
        var before = StoredFileCount();
        var photo = await Read<PhotoResponse>(await owner.PostAsync(url, FileForm(Jpeg)));
        Assert.Equal(before + 1, StoredFileCount());

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(photo.Url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync(url, FileForm(Jpeg))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync(photo.Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Factory.CreateClient().GetAsync(photo.Url)).StatusCode);

        // Başka portföyün yolu üzerinden de erişilemez.
        var otherProperty = await NewProperty(other);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/properties/{otherProperty.Id}/photos/{photo.Id}")).StatusCode);

        (await owner.DeleteAsync($"/properties/{property.Id}")).EnsureSuccessStatusCode();
        Assert.Equal(before, StoredFileCount());
    }

    [Fact]
    public async Task Viewing_lifecycle_and_today()
    {
        var client = await NewUserClient();
        var property = await NewProperty(client);
        var customer = await Read<CustomerResponse>(await client.PostAsJsonAsync("/customers", Buyer(), Json));

        var now = DateTimeOffset.UtcNow;
        var today = await Read<ViewingResponse>(await client.PostAsJsonAsync("/viewings",
            new ViewingRequest(customer.Id, property.Id, now, 30, "Kapıda buluş"), Json));
        var nextWeek = await Read<ViewingResponse>(await client.PostAsJsonAsync("/viewings",
            new ViewingRequest(customer.Id, property.Id, now.AddDays(7), null, null), Json));
        Assert.Equal(ViewingOutcome.Pending, today.Outcome);
        Assert.Equal(customer.FullName, today.CustomerName);

        Assert.Equal(2, (await Read<List<ViewingResponse>>(await client.GetAsync("/viewings"))).Count);
        var from = Uri.EscapeDataString(now.AddDays(1).ToString("o"));
        var filtered = await Read<List<ViewingResponse>>(await client.GetAsync($"/viewings?from={from}"));
        Assert.Equal(nextWeek.Id, Assert.Single(filtered).Id);

        var dash = await Read<TodayResponse>(await client.GetAsync("/today"));
        Assert.Equal(today.Id, Assert.Single(dash.TodayViewings).Id);

        var moved = await Read<ViewingResponse>(await client.PutAsJsonAsync($"/viewings/{nextWeek.Id}",
            new ViewingRequest(customer.Id, property.Id, now.AddDays(8), 60, "Ertelendi"), Json));
        Assert.Equal(60, moved.ReminderMinutes);

        var liked = await Read<ViewingResponse>(await client.PutAsJsonAsync($"/viewings/{today.Id}/outcome",
            new ViewingOutcomeRequest(ViewingOutcome.Liked, "Balkonu beğendi"), Json));
        Assert.Equal(ViewingOutcome.Liked, liked.Outcome);
        Assert.Equal("Balkonu beğendi", liked.Note);

        await Read<ViewingResponse>(await client.PutAsJsonAsync($"/viewings/{today.Id}/outcome",
            new ViewingOutcomeRequest(ViewingOutcome.Cancelled, null), Json));
        Assert.Empty((await Read<TodayResponse>(await client.GetAsync("/today"))).TodayViewings);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/viewings/{nextWeek.Id}")).StatusCode);
        Assert.Single(await Read<List<ViewingResponse>>(await client.GetAsync("/viewings")));
    }

    [Fact]
    public async Task Viewings_cannot_cross_users()
    {
        var a = await NewUserClient();
        var b = await NewUserClient();
        var aProperty = await NewProperty(a);
        var aCustomer = await Read<CustomerResponse>(await a.PostAsJsonAsync("/customers", Buyer(), Json));
        var bProperty = await NewProperty(b);
        var bCustomer = await Read<CustomerResponse>(await b.PostAsJsonAsync("/customers", Buyer(), Json));
        var viewing = await Read<ViewingResponse>(await a.PostAsJsonAsync("/viewings",
            new ViewingRequest(aCustomer.Id, aProperty.Id, DateTimeOffset.UtcNow, null, null), Json));

        var when = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsJsonAsync("/viewings", new ViewingRequest(aCustomer.Id, bProperty.Id, when, null, null), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsJsonAsync("/viewings", new ViewingRequest(bCustomer.Id, aProperty.Id, when, null, null), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/viewings/{viewing.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"/viewings/{viewing.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"/viewings/{viewing.Id}/outcome", new ViewingOutcomeRequest(ViewingOutcome.Liked, null), Json)).StatusCode);
        Assert.Empty(await Read<List<ViewingResponse>>(await b.GetAsync("/viewings")));
    }
}
