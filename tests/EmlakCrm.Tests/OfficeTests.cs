using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;

namespace EmlakCrm.Tests;

public class OfficeTests(ApiFactory factory) : ApiTestBase(factory), IClassFixture<ApiFactory>
{
    private async Task<(HttpClient Client, AuthResponse Auth)> Register(string? inviteCode = null, string? email = null)
    {
        var client = Factory.CreateClient();
        var res = await client.PostAsJsonAsync("/auth/register",
            new RegisterRequest(email ?? $"{Guid.NewGuid():N}@test.local", "Sifre12345", "Test Danışman", null, "Test Ofisi", inviteCode), Json);
        var auth = await Read<AuthResponse>(res);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth);
    }

    /// <summary>Yönetici ve ona davetle katılmış bir danışman.</summary>
    private async Task<(HttpClient Manager, HttpClient Agent, AuthResponse AgentAuth)> NewOffice()
    {
        var (manager, managerAuth) = await Register();
        var email = $"{Guid.NewGuid():N}@test.local";
        var invitation = await Read<InvitationResponse>(await manager.PostAsJsonAsync("/office/invitations", new InvitationRequest(email), Json));
        var (agent, agentAuth) = await Register(invitation.Code, email);
        Assert.Equal(managerAuth.OfficeId, agentAuth.OfficeId);
        return (manager, agent, agentAuth);
    }

    [Fact]
    public async Task First_user_becomes_manager_and_invited_user_becomes_agent()
    {
        var (_, managerAuth) = await Register();
        Assert.Equal(UserRole.Manager, managerAuth.Role);
        var (_, _, agentAuth) = await NewOffice();
        Assert.Equal(UserRole.Agent, agentAuth.Role);
    }

    [Fact]
    public async Task Invite_code_only_works_once_and_for_its_email()
    {
        var (manager, _) = await Register();
        var email = $"{Guid.NewGuid():N}@test.local";
        var invitation = await Read<InvitationResponse>(await manager.PostAsJsonAsync("/office/invitations", new InvitationRequest(email), Json));

        var wrongEmail = await Factory.CreateClient().PostAsJsonAsync("/auth/register",
            new RegisterRequest($"{Guid.NewGuid():N}@test.local", "Sifre12345", "X Y", null, null, invitation.Code), Json);
        Assert.Equal(HttpStatusCode.BadRequest, wrongEmail.StatusCode);

        await Register(invitation.Code, email);
        var again = await Factory.CreateClient().PostAsJsonAsync("/auth/register",
            new RegisterRequest(email + ".x", "Sifre12345", "X Y", null, null, invitation.Code), Json);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task Agent_sees_only_own_customers_manager_sees_all()
    {
        var (manager, agent, _) = await NewOffice();
        var mine = await Read<CustomerResponse>(await agent.PostAsJsonAsync("/customers", Buyer("Danışmanın"), Json));
        var managers = await Read<CustomerResponse>(await manager.PostAsJsonAsync("/customers", Buyer("Yöneticinin"), Json));

        var agentList = await Read<List<CustomerResponse>>(await agent.GetAsync("/customers"));
        Assert.Equal(mine.Id, Assert.Single(agentList).Id);
        Assert.Equal(HttpStatusCode.NotFound, (await agent.GetAsync($"/customers/{managers.Id}")).StatusCode);

        var managerList = await Read<List<CustomerResponse>>(await manager.GetAsync("/customers"));
        Assert.Equal(2, managerList.Count);
    }

    [Fact]
    public async Task Other_offices_are_fully_isolated()
    {
        var (a, _, _) = await NewOffice();
        var (b, _) = await Register();
        var customer = await Read<CustomerResponse>(await a.PostAsJsonAsync("/customers", Buyer(), Json));
        var property = await Read<PropertyResponse>(await a.PostAsJsonAsync("/properties", KadikoyFlat(), Json));

        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/customers/{customer.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/properties/{property.Id}")).StatusCode);
        Assert.Empty(await Read<List<PropertyResponse>>(await b.GetAsync("/properties")));
        var assign = await b.PostAsJsonAsync("/office/assignments", new AssignmentRequest([customer.Id], null), Json);
        Assert.Equal(HttpStatusCode.BadRequest, assign.StatusCode);
    }

    [Fact]
    public async Task Properties_are_shared_in_office_but_only_owner_or_manager_edits()
    {
        var (manager, agent, _) = await NewOffice();
        var (_, other, _) = await NewOffice();
        var property = await Read<PropertyResponse>(await manager.PostAsJsonAsync("/properties", KadikoyFlat(), Json));

        Assert.Equal(property.Id, Assert.Single(await Read<List<PropertyResponse>>(await agent.GetAsync("/properties"))).Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PutAsJsonAsync($"/properties/{property.Id}", KadikoyFlat(5_000_000), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.DeleteAsync($"/properties/{property.Id}")).StatusCode);

        var mine = await Read<PropertyResponse>(await agent.PostAsJsonAsync("/properties", KadikoyFlat(), Json));
        Assert.Equal(HttpStatusCode.OK, (await manager.PutAsJsonAsync($"/properties/{mine.Id}", KadikoyFlat(4_000_000), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/properties/{property.Id}")).StatusCode);
    }

    [Fact]
    public async Task Property_matches_customers_of_other_agents_but_agent_sees_only_own_matches()
    {
        var (manager, agent, _) = await NewOffice();
        var managersCustomer = await Read<CustomerResponse>(await manager.PostAsJsonAsync("/customers", Buyer("Yöneticinin"), Json));
        await Read<NeedResponse>(await manager.PutAsJsonAsync($"/customers/{managersCustomer.Id}/need", KadikoyNeed(), Json));

        var property = await Read<PropertyResponse>(await agent.PostAsJsonAsync("/properties", KadikoyFlat(), Json));

        Assert.Single(await Read<List<MatchResponse>>(await manager.GetAsync($"/properties/{property.Id}/matches")));
        Assert.Empty(await Read<List<MatchResponse>>(await agent.GetAsync($"/properties/{property.Id}/matches")));
    }

    [Fact]
    public async Task Manager_assigns_customer_and_matches_follow_the_new_owner()
    {
        var (manager, agent, agentAuth) = await NewOffice();
        var customer = await Read<CustomerResponse>(await manager.PostAsJsonAsync("/customers", Buyer(), Json));
        await Read<NeedResponse>(await manager.PutAsJsonAsync($"/customers/{customer.Id}/need", KadikoyNeed(), Json));
        var property = await Read<PropertyResponse>(await manager.PostAsJsonAsync("/properties", KadikoyFlat(), Json));
        await manager.PostAsJsonAsync($"/customers/{customer.Id}/notes", new NoteRequest("Kredi ön onayı var"), Json);

        Assert.Empty(await Read<List<CustomerResponse>>(await agent.GetAsync("/customers")));

        var assigned = await Read<List<CustomerResponse>>(await manager.PostAsJsonAsync(
            "/office/assignments", new AssignmentRequest([customer.Id], agentAuth.UserId), Json));
        Assert.Equal(agentAuth.UserId, Assert.Single(assigned).AssignedUserId);

        Assert.Equal(customer.Id, Assert.Single(await Read<List<CustomerResponse>>(await agent.GetAsync("/customers"))).Id);
        Assert.Single(await Read<List<NoteResponse>>(await agent.GetAsync($"/customers/{customer.Id}/notes")));
        Assert.Single(await Read<List<MatchResponse>>(await agent.GetAsync($"/customers/{customer.Id}/matches")));

        // Atanmamışa döndürülünce yalnızca yönetici görür.
        await manager.PostAsJsonAsync("/office/assignments", new AssignmentRequest([customer.Id], null), Json);
        Assert.Empty(await Read<List<CustomerResponse>>(await agent.GetAsync("/customers")));
        var unassigned = await Read<List<CustomerResponse>>(await manager.GetAsync("/customers?unassigned=true"));
        Assert.Equal(customer.Id, Assert.Single(unassigned).Id);
    }

    [Fact]
    public async Task Manager_only_endpoints_reject_agents()
    {
        var (_, agent, agentAuth) = await NewOffice();
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.GetAsync("/office/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.GetAsync("/office/performance")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.GetAsync("/office/invitations")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync("/office/invitations", new InvitationRequest("a@b.co"), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync("/office/assignments", new AssignmentRequest([Guid.NewGuid()], agentAuth.UserId), Json)).StatusCode);

        // Danışman ofis üyelerini görür ama rakamları görmez.
        var office = await Read<OfficeResponse>(await agent.GetAsync("/office"));
        Assert.Equal(2, office.Members.Count);
        Assert.All(office.Members, m => Assert.Null(m.CustomerCount));
    }

    [Fact]
    public async Task Dashboard_and_performance_count_per_agent()
    {
        var (manager, agent, agentAuth) = await NewOffice();
        var customer = await Read<CustomerResponse>(await agent.PostAsJsonAsync("/customers", Buyer(), Json));
        var property = await Read<PropertyResponse>(await agent.PostAsJsonAsync("/properties", KadikoyFlat(), Json));
        var viewing = await Read<ViewingResponse>(await agent.PostAsJsonAsync("/viewings",
            new ViewingRequest(customer.Id, property.Id, DateTimeOffset.UtcNow, null, null), Json));
        await Read<ViewingResponse>(await agent.PutAsJsonAsync($"/viewings/{viewing.Id}/outcome",
            new ViewingOutcomeRequest(ViewingOutcome.Liked, null), Json));
        await agent.PostAsJsonAsync($"/customers/{customer.Id}/followups",
            new FollowUpRequest(DateTimeOffset.UtcNow.AddDays(-3), "Ara"), Json);
        await manager.PostAsJsonAsync("/customers", Buyer("Atanmamış"), Json);
        var unassigned = (await Read<List<CustomerResponse>>(await manager.GetAsync("/customers"))).First(c => c.FullName == "Atanmamış");
        await manager.PostAsJsonAsync("/office/assignments", new AssignmentRequest([unassigned.Id], null), Json);

        var dash = await Read<OfficeDashboardResponse>(await manager.GetAsync("/office/dashboard"));
        Assert.Equal(1, dash.ActiveProperties);
        Assert.Equal(1, dash.UnassignedCustomers);
        Assert.Equal(1, dash.OverdueFollowUps);
        var me = dash.Agents.Single(a => a.UserId == agentAuth.UserId);
        Assert.Equal(1, me.Viewings);
        Assert.Equal(1, me.LikedViewings);
        Assert.Equal(1, me.OverdueFollowUps);

        await agent.PutAsJsonAsync($"/properties/{property.Id}", KadikoyFlat(status: PropertyStatus.Sold), Json);
        var perf = await Read<PerformanceResponse>(await manager.GetAsync("/office/performance"));
        Assert.Equal(1, perf.Agents.Single(a => a.UserId == agentAuth.UserId).Closings);
    }

    [Fact]
    public async Task Matches_explain_their_score()
    {
        var (client, _) = await Register();
        var customer = await Read<CustomerResponse>(await client.PostAsJsonAsync("/customers", Buyer(), Json));
        await Read<NeedResponse>(await client.PutAsJsonAsync($"/customers/{customer.Id}/need", KadikoyNeed(), Json));
        await Read<PropertyResponse>(await client.PostAsJsonAsync("/properties", KadikoyFlat(price: 5_450_000), Json));

        var match = Assert.Single(await Read<List<MatchResponse>>(await client.GetAsync($"/customers/{customer.Id}/matches")));
        Assert.Contains(match.Reasons, r => r.IsPositive && r.Text == "İlçe uyuyor");
        Assert.Contains(match.Reasons, r => !r.IsPositive && r.Text == "Bütçenin %9 üstünde");
    }

    [Fact]
    public async Task Sale_property_can_be_shared_only_with_eids_approval_and_valid_authorization()
    {
        var (client, _) = await Register();
        var none = await Read<PropertyResponse>(await client.PostAsJsonAsync("/properties", KadikoyFlat(), Json));
        Assert.False(none.CanShare);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var approved = await Read<PropertyResponse>(await client.PostAsJsonAsync("/properties",
            KadikoyFlat() with { EidsStatus = EidsStatus.Approved, AuthorizationEndDate = today.AddDays(90) }, Json));
        Assert.True(approved.CanShare);

        var expired = await Read<PropertyResponse>(await client.PostAsJsonAsync("/properties",
            KadikoyFlat() with { EidsStatus = EidsStatus.Approved, AuthorizationEndDate = today.AddDays(-5) }, Json));
        Assert.False(expired.CanShare);

        var rent = await Read<PropertyResponse>(await client.PostAsJsonAsync("/properties",
            KadikoyFlat() with { ListingType = ListingType.Rent }, Json));
        Assert.True(rent.CanShare);
    }

    [Fact]
    public async Task Today_lists_reasons_and_expiring_authorizations()
    {
        var (client, _) = await Register();
        var owner = await Read<CustomerResponse>(await client.PostAsJsonAsync("/customers", Buyer("Hakan Öz"), Json));
        var buyer = await Read<CustomerResponse>(await client.PostAsJsonAsync("/customers", Buyer("Mehmet Kaya"), Json));
        await Read<NeedResponse>(await client.PutAsJsonAsync($"/customers/{buyer.Id}/need", KadikoyNeed(), Json));
        await client.PostAsJsonAsync($"/customers/{owner.Id}/followups", new FollowUpRequest(DateTimeOffset.UtcNow.AddDays(-2), "Geri ara"), Json);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var property = await Read<PropertyResponse>(await client.PostAsJsonAsync("/properties",
            KadikoyFlat() with { OwnerCustomerId = owner.Id, EidsStatus = EidsStatus.Approved, AuthorizationEndDate = today.AddDays(5) }, Json));

        var res = await Read<TodayResponse>(await client.GetAsync("/today"));
        var exp = Assert.Single(res.ExpiringAuthorizations);
        Assert.Equal(property.Id, exp.PropertyId);
        Assert.Equal("Hakan Öz", exp.OwnerName);

        Assert.Contains(res.Actions, a => a.Kind == TodayActionKind.OverdueFollowUp && a.Title == "Hakan Öz");
        Assert.Contains(res.Actions, a => a.Kind == TodayActionKind.NewMatches && a.Title == "Mehmet Kaya");
        Assert.Contains(res.Actions, a => a.Kind == TodayActionKind.AuthorizationExpiring && a.Reason.StartsWith("Yetki"));
    }
}
