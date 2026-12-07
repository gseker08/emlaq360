using EmlakCrm.Api.Contracts;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;
using EmlakCrm.Infrastructure;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmlakCrm.Api.Controllers;

[Route("properties")]
public class PropertiesController(AppDbContext db, MatchService matches, IFileStorage storage) : ApiControllerBase
{
    [HttpGet]
    public async Task<List<PropertyResponse>> List([FromQuery] PropertyStatus? status, CancellationToken ct)
    {
        var q = db.Properties.Where(p => p.UserId == UserId);
        if (status is not null) q = q.Where(p => p.Status == status);
        return (await q.OrderByDescending(p => p.CreatedAt).ToListAsync(ct)).Select(p => p.ToResponse()).ToList();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PropertyResponse>> Get(Guid id, CancellationToken ct)
    {
        var p = await Find(id, ct);
        return p is null ? NotFound() : p.ToResponse();
    }

    [HttpPost]
    public async Task<ActionResult<PropertyResponse>> Create(PropertyRequest req, CancellationToken ct)
    {
        if (!await OwnerIsValid(req.OwnerCustomerId, ct))
            return BadRequest(new { message = "Mülk sahibi müşteri bulunamadı." });

        var p = new Property { UserId = UserId };
        Apply(p, req);
        p.PriceHistory.Add(new PropertyPriceHistory { Price = p.Price });
        db.Properties.Add(p);
        await db.SaveChangesAsync(ct);
        await matches.RecomputeForPropertyAsync(p.Id, ct);
        return CreatedAtAction(nameof(Get), new { id = p.Id }, p.ToResponse());
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PropertyResponse>> Update(Guid id, PropertyRequest req, CancellationToken ct)
    {
        var p = await Find(id, ct);
        if (p is null) return NotFound();
        if (!await OwnerIsValid(req.OwnerCustomerId, ct))
            return BadRequest(new { message = "Mülk sahibi müşteri bulunamadı." });

        if (p.Price != req.Price)
            db.PropertyPriceHistory.Add(new PropertyPriceHistory { PropertyId = p.Id, Price = req.Price });
        Apply(p, req);
        await db.SaveChangesAsync(ct);
        await matches.RecomputeForPropertyAsync(p.Id, ct);
        return p.ToResponse();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var p = await Find(id, ct);
        if (p is null) return NotFound();
        var photoKeys = await db.PropertyPhotos.Where(x => x.PropertyId == id).Select(x => x.StorageKey).ToListAsync(ct);
        db.Properties.Remove(p);
        await db.SaveChangesAsync(ct);
        foreach (var key in photoKeys) storage.Delete(key);
        return NoContent();
    }

    [HttpGet("{id:guid}/matches")]
    public async Task<ActionResult<List<MatchResponse>>> Matches(Guid id, CancellationToken ct)
    {
        if (await Find(id, ct) is null) return NotFound();
        var list = await db.Matches
            .Include(m => m.Property).Include(m => m.CustomerNeed!.Customer)
            .Where(m => m.PropertyId == id)
            .OrderByDescending(m => m.Score).ToListAsync(ct);
        return list.Select(m => m.ToResponse()).ToList();
    }

    private Task<Property?> Find(Guid id, CancellationToken ct) =>
        db.Properties.FirstOrDefaultAsync(p => p.Id == id && p.UserId == UserId, ct);

    private async Task<bool> OwnerIsValid(Guid? ownerId, CancellationToken ct) =>
        ownerId is null || await db.Customers.AnyAsync(c => c.Id == ownerId && c.UserId == UserId, ct);

    private static void Apply(Property p, PropertyRequest req)
    {
        p.Title = req.Title.Trim();
        p.ListingType = req.ListingType;
        p.PropertyType = req.PropertyType;
        p.City = req.City.Trim();
        p.District = req.District.Trim();
        p.Address = req.Address;
        p.Price = req.Price;
        p.Rooms = req.Rooms;
        p.Area = req.Area;
        p.Description = req.Description;
        p.Status = req.Status;
        p.OwnerCustomerId = req.OwnerCustomerId;
    }
}
