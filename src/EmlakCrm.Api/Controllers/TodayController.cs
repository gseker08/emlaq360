using EmlakCrm.Api.Contracts;
using EmlakCrm.Api.Services;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmlakCrm.Api.Controllers;

[Route("today")]
public class TodayController(AppDbContext db) : ApiControllerBase
{
    /// <summary>Yetkisi bu kadar gün içinde bitecek portföyler Bugün'de uyarı olarak çıkar.</summary>
    public const int AuthorizationWarningDays = 14;

    [HttpGet]
    public async Task<TodayResponse> Get(CancellationToken ct)
    {
        var today = Clock.TodayInIstanbul();
        var dayStart = Clock.StartOfDayUtc(today);
        var dayEnd = Clock.StartOfDayUtc(today.AddDays(1));
        var visible = VisibleCustomers(db).Select(c => c.Id);

        var followUps = await db.FollowUps.Include(f => f.Customer)
            .Where(f => visible.Contains(f.CustomerId) && !f.IsDone && f.DueDate < dayEnd)
            .OrderBy(f => f.DueDate).ToListAsync(ct);

        var viewings = await db.Viewings.Include(v => v.Customer).Include(v => v.Property)
            .Where(v => visible.Contains(v.CustomerId) && v.StartAt >= dayStart && v.StartAt < dayEnd
                     && v.Outcome != ViewingOutcome.Cancelled)
            .OrderBy(v => v.StartAt).ToListAsync(ct);

        var newMatches = await db.Matches
            .Include(m => m.Property).Include(m => m.CustomerNeed!.Customer)
            .Where(m => !m.IsSeen && visible.Contains(m.CustomerNeed!.CustomerId))
            .OrderByDescending(m => m.Score).Take(20).ToListAsync(ct);

        // Yetki uyarısı: danışman kendi portföylerini, yönetici ofisin tümünü görür.
        var (userId, isManager) = (UserId, IsManager);
        var limit = today.AddDays(AuthorizationWarningDays);
        var expiring = await OfficeProperties(db)
            .Where(p => (isManager || p.UserId == userId) && p.Status == PropertyStatus.Active
                     && p.ListingType == ListingType.Sale
                     && p.AuthorizationEndDate != null && p.AuthorizationEndDate <= limit)
            .OrderBy(p => p.AuthorizationEndDate).ToListAsync(ct);
        var ownerIds = expiring.Where(p => p.OwnerCustomerId != null).Select(p => p.OwnerCustomerId!.Value).ToList();
        var owners = await db.Customers.Where(c => ownerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);

        var expiringResponses = expiring.Select(p =>
        {
            var owner = p.OwnerCustomerId is { } id && owners.TryGetValue(id, out var o) ? o : null;
            return new ExpiringAuthorizationResponse(
                p.Id, p.Title, p.AuthorizationEndDate!.Value, p.AuthorizationEndDate.Value.DayNumber - today.DayNumber,
                p.OwnerCustomerId, owner?.FullName, owner?.Phone);
        }).ToList();

        var overdue = followUps.Where(f => f.DueDate < dayStart).Select(f => f.ToResponse()).ToList();
        var matchResponses = newMatches.Select(m => m.ToResponse()).ToList();

        return new TodayResponse(
            overdue,
            followUps.Where(f => f.DueDate >= dayStart).Select(f => f.ToResponse()).ToList(),
            viewings.Select(v => v.ToResponse()).ToList(),
            matchResponses,
            expiringResponses,
            BuildActions(overdue, matchResponses, expiringResponses, followUps));
    }

    /// <summary>
    /// "Kimi aramalı, neden" listesi. Her satır tek bir kişiye ve tek bir nedene bağlıdır;
    /// aynı müşteri hem geciken takipte hem eşleşmede varsa en acil neden (gecikme) gösterilir.
    /// </summary>
    private static List<TodayActionResponse> BuildActions(
        List<FollowUpResponse> overdue, List<MatchResponse> matches,
        List<ExpiringAuthorizationResponse> expiring, List<FollowUp> followUpEntities)
    {
        var actions = new List<TodayActionResponse>();
        var phones = followUpEntities.GroupBy(f => f.CustomerId).ToDictionary(g => g.Key, g => g.First().Customer!.Phone);
        var called = new HashSet<Guid>();

        foreach (var f in overdue)
        {
            var days = Math.Max(1, (int)Math.Ceiling((DateTime.UtcNow - f.DueDate).TotalDays));
            actions.Add(new(TodayActionKind.OverdueFollowUp, $"Takip {days} gün gecikti", f.CustomerName, f.Text,
                f.CustomerId, phones.GetValueOrDefault(f.CustomerId), null));
            called.Add(f.CustomerId);
        }

        foreach (var g in matches.Where(m => !called.Contains(m.CustomerId)).GroupBy(m => m.CustomerId))
        {
            var best = g.OrderByDescending(m => m.Score).First();
            actions.Add(new(TodayActionKind.NewMatches, $"{g.Count()} yeni eşleşme", best.CustomerName,
                $"En iyisi %{best.Score} · {best.PropertyTitle}", best.CustomerId, best.CustomerPhone, best.PropertyId));
        }

        foreach (var e in expiring)
        {
            var reason = e.DaysLeft < 0 ? $"Yetki {-e.DaysLeft} gün önce bitti"
                : e.DaysLeft == 0 ? "Yetki bugün bitiyor" : $"Yetki {e.DaysLeft} gün sonra bitiyor";
            actions.Add(new(TodayActionKind.AuthorizationExpiring, reason, e.OwnerName ?? e.PropertyTitle,
                $"{e.PropertyTitle} · yetkiyi yenilemesi için ara", e.OwnerCustomerId, e.OwnerPhone, e.PropertyId));
        }
        return actions;
    }
}
