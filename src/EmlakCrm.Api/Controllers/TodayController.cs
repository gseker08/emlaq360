using EmlakCrm.Api.Contracts;
using EmlakCrm.Contracts;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmlakCrm.Api.Controllers;

[Route("today")]
public class TodayController(AppDbContext db) : ApiControllerBase
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    [HttpGet]
    public async Task<TodayResponse> Get(CancellationToken ct)
    {
        // "Bugün" Türkiye saatine göre hesaplanır.
        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Istanbul);
        var dayStart = TimeZoneInfo.ConvertTimeToUtc(nowLocal.Date, Istanbul);
        var dayEnd = dayStart.AddDays(1);

        var followUps = await db.FollowUps.Include(f => f.Customer)
            .Where(f => f.Customer!.UserId == UserId && !f.IsDone && f.DueDate < dayEnd)
            .OrderBy(f => f.DueDate).ToListAsync(ct);

        var viewings = await db.Viewings.Include(v => v.Customer).Include(v => v.Property)
            .Where(v => v.Customer!.UserId == UserId && v.StartAt >= dayStart && v.StartAt < dayEnd
                     && v.Outcome != EmlakCrm.Domain.ViewingOutcome.Cancelled)
            .OrderBy(v => v.StartAt).ToListAsync(ct);

        var newMatches = await db.Matches
            .Include(m => m.Property).Include(m => m.CustomerNeed!.Customer)
            .Where(m => m.Property!.UserId == UserId && !m.IsSeen)
            .OrderByDescending(m => m.Score).Take(20).ToListAsync(ct);

        return new TodayResponse(
            followUps.Where(f => f.DueDate < dayStart).Select(f => f.ToResponse()).ToList(),
            followUps.Where(f => f.DueDate >= dayStart).Select(f => f.ToResponse()).ToList(),
            viewings.Select(v => v.ToResponse()).ToList(),
            newMatches.Select(m => m.ToResponse()).ToList());
    }
}
