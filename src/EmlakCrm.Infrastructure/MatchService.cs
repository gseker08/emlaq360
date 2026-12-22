using EmlakCrm.Application.Matching;
using EmlakCrm.Domain;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EmlakCrm.Infrastructure;

/// <summary>Portföy veya talep değişince eşleşmeleri yeniden hesaplar. Eşleştirme ofis içinde yapılır: bir danışmanın portföyü ofisteki tüm taleplerle eşleşir.</summary>
public class MatchService(AppDbContext db)
{
    public async Task RecomputeForPropertyAsync(Guid propertyId, CancellationToken ct = default)
    {
        var property = await db.Properties.FirstAsync(p => p.Id == propertyId, ct);
        db.Matches.RemoveRange(await db.Matches.Where(m => m.PropertyId == propertyId).ToListAsync(ct));

        if (property.Status == PropertyStatus.Active)
        {
            var needs = await db.CustomerNeeds
                .Where(n => n.Customer!.OfficeId == property.OfficeId
                         && n.Customer.Status == CustomerStatus.Active
                         && n.ListingType == property.ListingType
                         && n.PropertyType == property.PropertyType)
                .ToListAsync(ct);
            AddMatches(needs.Select(n => (n, property)));
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task RecomputeForNeedAsync(Guid needId, CancellationToken ct = default)
    {
        var need = await db.CustomerNeeds.Include(n => n.Customer).FirstAsync(n => n.Id == needId, ct);
        db.Matches.RemoveRange(await db.Matches.Where(m => m.CustomerNeedId == needId).ToListAsync(ct));

        if (need.Customer!.Status == CustomerStatus.Active)
        {
            var properties = await db.Properties
                .Where(p => p.OfficeId == need.Customer.OfficeId
                         && p.Status == PropertyStatus.Active
                         && p.ListingType == need.ListingType
                         && p.PropertyType == need.PropertyType)
                .ToListAsync(ct);
            AddMatches(properties.Select(p => (need, p)));
        }
        await db.SaveChangesAsync(ct);
    }

    private void AddMatches(IEnumerable<(CustomerNeed Need, Property Property)> pairs)
    {
        foreach (var (need, property) in pairs)
        {
            var score = MatchScorer.Score(need, property);
            if (score >= MatchScorer.MatchThreshold)
                db.Matches.Add(new Match { CustomerNeedId = need.Id, PropertyId = property.Id, Score = score });
        }
    }
}
