using System.Security.Cryptography;
using EmlakCrm.Api.Contracts;
using EmlakCrm.Api.Services;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;
using EmlakCrm.Infrastructure;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmlakCrm.Api.Controllers;

[Route("office")]
public class OfficeController(AppDbContext db, MatchService matches) : ApiControllerBase
{
    private const string ManagerOnly = "Bu işlem yalnızca ofis yöneticisine açıktır.";

    /// <summary>Ofis ve üyeleri. Kayıt sayıları yalnızca yöneticiye döner.</summary>
    [HttpGet]
    public async Task<OfficeResponse> Get(CancellationToken ct)
    {
        var office = await db.Offices.FirstAsync(o => o.Id == OfficeId, ct);
        var users = await db.Users.Where(u => u.OfficeId == OfficeId).OrderBy(u => u.Role).ThenBy(u => u.FullName).ToListAsync(ct);

        Dictionary<Guid, int> props = new(), customers = new(), overdue = new();
        if (IsManager)
        {
            props = await OfficeProperties(db).Where(p => p.Status == PropertyStatus.Active)
                .GroupBy(p => p.UserId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
            customers = await db.Customers.Where(c => c.OfficeId == OfficeId && c.UserId != null && c.Status == CustomerStatus.Active)
                .GroupBy(c => c.UserId!.Value).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
            overdue = await OverdueByAgent(ct);
        }
        var members = users.Select(u => new MemberResponse(
            u.Id, u.FullName, u.Email, u.Role,
            IsManager ? props.GetValueOrDefault(u.Id) : null,
            IsManager ? customers.GetValueOrDefault(u.Id) : null,
            IsManager ? overdue.GetValueOrDefault(u.Id) : null)).ToList();
        return new OfficeResponse(office.Id, office.Name, members);
    }

    [HttpGet("invitations")]
    public async Task<ActionResult<List<InvitationResponse>>> Invitations(CancellationToken ct)
    {
        if (!IsManager) return Forbidden(ManagerOnly);
        var list = await db.Invitations.Where(i => i.OfficeId == OfficeId).OrderByDescending(i => i.CreatedAt).ToListAsync(ct);
        return list.Select(ToResponse).ToList();
    }

    /// <summary>Danışmanı ofise çağırır. Dönen kod, danışmanın aynı e-postayla kayıt olurken girdiği koddur.</summary>
    [HttpPost("invitations")]
    public async Task<ActionResult<InvitationResponse>> Invite(InvitationRequest req, CancellationToken ct)
    {
        if (!IsManager) return Forbidden(ManagerOnly);
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            return Conflict(new { message = "Bu e-posta ile kayıtlı bir hesap var." });

        var existing = await db.Invitations.FirstOrDefaultAsync(i => i.OfficeId == OfficeId && i.Email == email && i.AcceptedAt == null, ct);
        if (existing is not null) return ToResponse(existing);

        var invitation = new Invitation { OfficeId = OfficeId, Email = email, Code = NewCode() };
        db.Invitations.Add(invitation);
        await db.SaveChangesAsync(ct);
        return ToResponse(invitation);
    }

    [HttpDelete("invitations/{id:guid}")]
    public async Task<IActionResult> CancelInvitation(Guid id, CancellationToken ct)
    {
        if (!IsManager) return Forbidden(ManagerOnly);
        var i = await db.Invitations.FirstOrDefaultAsync(x => x.Id == id && x.OfficeId == OfficeId && x.AcceptedAt == null, ct);
        if (i is null) return NotFound();
        db.Invitations.Remove(i);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Müşterileri danışmana atar ya da devreder; <c>UserId</c> boşsa atanmamışa döner.
    /// Müşterinin notları, takipleri ve gösterimleri onunla birlikte taşınır. Eşleşmeler yeni sahibe göre yenilenir.
    /// </summary>
    [HttpPost("assignments")]
    public async Task<ActionResult<List<CustomerResponse>>> Assign(AssignmentRequest req, CancellationToken ct)
    {
        if (!IsManager) return Forbidden(ManagerOnly);
        if (req.UserId is { } target && !await db.Users.AnyAsync(u => u.Id == target && u.OfficeId == OfficeId, ct))
            return BadRequest(new { message = "Danışman bu ofiste bulunamadı." });

        var ids = req.CustomerIds.Distinct().ToList();
        var customers = await db.Customers.Include(c => c.Need).Where(c => c.OfficeId == OfficeId && ids.Contains(c.Id)).ToListAsync(ct);
        if (customers.Count != ids.Count) return BadRequest(new { message = "Bazı müşteriler bu ofiste bulunamadı." });

        foreach (var c in customers) c.UserId = req.UserId;
        await db.SaveChangesAsync(ct);
        foreach (var c in customers.Where(c => c.Need is not null)) await matches.RecomputeForNeedAsync(c.Need!.Id, ct);
        return customers.Select(c => c.ToResponse()).ToList();
    }

    /// <summary>Ofis paneli: haftalık özet, atanmayı bekleyenler ve danışman başına rakamlar.</summary>
    [HttpGet("dashboard")]
    public async Task<ActionResult<OfficeDashboardResponse>> Dashboard(CancellationToken ct)
    {
        if (!IsManager) return Forbidden(ManagerOnly);
        var today = Clock.TodayInIstanbul();
        var from = Clock.StartOfDayUtc(Clock.StartOfWeek(today));
        var to = Clock.StartOfDayUtc(today.AddDays(1));
        var agents = await Performance(from, to, ct);

        return new OfficeDashboardResponse(
            await OfficeProperties(db).CountAsync(p => p.Status == PropertyStatus.Active, ct),
            await db.Customers.CountAsync(c => c.OfficeId == OfficeId && c.Status == CustomerStatus.Active, ct),
            agents.Sum(a => a.Viewings),
            await db.Customers.CountAsync(c => c.OfficeId == OfficeId && c.UserId == null && c.Status == CustomerStatus.Active, ct),
            agents.Sum(a => a.OverdueFollowUps),
            await OfficeProperties(db).CountAsync(p => p.Status == PropertyStatus.Active && p.ListingType == ListingType.Sale
                && p.AuthorizationEndDate != null && p.AuthorizationEndDate <= today.AddDays(TodayController.AuthorizationWarningDays), ct),
            agents);
    }

    /// <summary>Ekip performansı. <c>from</c> ve <c>to</c> verilmezse içinde bulunulan ay.</summary>
    [HttpGet("performance")]
    public async Task<ActionResult<PerformanceResponse>> GetPerformance(
        [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, CancellationToken ct)
    {
        if (!IsManager) return Forbidden(ManagerOnly);
        var today = Clock.TodayInIstanbul();
        var start = from?.UtcDateTime ?? Clock.StartOfDayUtc(new DateOnly(today.Year, today.Month, 1));
        var end = to?.UtcDateTime ?? Clock.StartOfDayUtc(today.AddDays(1));
        if (end <= start) return BadRequest(new { message = "Bitiş tarihi başlangıçtan sonra olmalı." });
        return new PerformanceResponse(start, end, await Performance(start, end, ct));
    }

    private async Task<List<AgentPerformanceResponse>> Performance(DateTime from, DateTime to, CancellationToken ct)
    {
        var users = await db.Users.Where(u => u.OfficeId == OfficeId).ToListAsync(ct);
        var viewings = await db.Viewings.Where(v => v.Customer!.OfficeId == OfficeId && v.StartAt >= from && v.StartAt < to
                && v.Outcome != ViewingOutcome.Cancelled && v.Customer.UserId != null)
            .GroupBy(v => v.Customer!.UserId!.Value)
            .Select(g => new { g.Key, Total = g.Count(), Liked = g.Count(v => v.Outcome == ViewingOutcome.Liked) })
            .ToDictionaryAsync(x => x.Key, ct);
        var newCustomers = await db.Customers.Where(c => c.OfficeId == OfficeId && c.UserId != null && c.CreatedAt >= from && c.CreatedAt < to)
            .GroupBy(c => c.UserId!.Value).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
        // Kapanış: dönem içinde satıldı ya da kiralandı durumuna geçmiş portföyler portföy sahibi danışmana yazılır.
        var closings = await OfficeProperties(db).Where(p => (p.Status == PropertyStatus.Sold || p.Status == PropertyStatus.Rented) && p.ClosedAt >= from && p.ClosedAt < to)
            .GroupBy(p => p.UserId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
        var overdue = await OverdueByAgent(ct);

        return users.Select(u => new AgentPerformanceResponse(
            u.Id, u.FullName,
            viewings.TryGetValue(u.Id, out var v) ? v.Total : 0, v?.Liked ?? 0,
            newCustomers.GetValueOrDefault(u.Id), overdue.GetValueOrDefault(u.Id), closings.GetValueOrDefault(u.Id)))
            .OrderByDescending(a => a.Viewings).ThenBy(a => a.FullName).ToList();
    }

    private async Task<Dictionary<Guid, int>> OverdueByAgent(CancellationToken ct)
    {
        var dayStart = Clock.StartOfDayUtc(Clock.TodayInIstanbul());
        return await db.FollowUps
            .Where(f => f.Customer!.OfficeId == OfficeId && f.Customer.UserId != null && !f.IsDone && f.DueDate < dayStart)
            .GroupBy(f => f.Customer!.UserId!.Value).Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N, ct);
    }

    private static InvitationResponse ToResponse(Invitation i) => new(i.Id, i.Email, i.Code, i.CreatedAt, i.AcceptedAt);

    /// <summary>Okunması kolay, karışan harfleri (0/O, 1/I) içermeyen 8 karakterlik kod.</summary>
    private static string NewCode()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return string.Create(8, 0, (span, _) => { for (var i = 0; i < span.Length; i++) span[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)]; });
    }
}
