using EmlakCrm.Api.Contracts;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmlakCrm.Api.Controllers;

[Route("viewings")]
public class ViewingsController(AppDbContext db) : ApiControllerBase
{
    [HttpGet]
    public async Task<List<ViewingResponse>> List(
        [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] Guid? customerId, [FromQuery] Guid? propertyId, CancellationToken ct)
    {
        var q = Query();
        if (from is not null) { var f = from.Value.UtcDateTime; q = q.Where(v => v.StartAt >= f); }
        if (to is not null) { var t = to.Value.UtcDateTime; q = q.Where(v => v.StartAt < t); }
        if (customerId is not null) q = q.Where(v => v.CustomerId == customerId);
        if (propertyId is not null) q = q.Where(v => v.PropertyId == propertyId);
        return (await q.OrderBy(v => v.StartAt).ToListAsync(ct)).Select(v => v.ToResponse()).ToList();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ViewingResponse>> Get(Guid id, CancellationToken ct)
    {
        var v = await Query().FirstOrDefaultAsync(x => x.Id == id, ct);
        return v is null ? NotFound() : v.ToResponse();
    }

    [HttpPost]
    public async Task<ActionResult<ViewingResponse>> Create(ViewingRequest req, CancellationToken ct)
    {
        var v = new Viewing();
        if (await Apply(v, req, ct) is { } error) return error;
        db.Viewings.Add(v);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = v.Id }, v.ToResponse());
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ViewingResponse>> Update(Guid id, ViewingRequest req, CancellationToken ct)
    {
        var v = await Query().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (v is null) return NotFound();
        if (await Apply(v, req, ct) is { } error) return error;
        await db.SaveChangesAsync(ct);
        return v.ToResponse();
    }

    /// <summary>Gösterim sonucunu kaydeder: beğendi, belki, beğenmedi veya iptal.</summary>
    [HttpPut("{id:guid}/outcome")]
    public async Task<ActionResult<ViewingResponse>> SetOutcome(Guid id, ViewingOutcomeRequest req, CancellationToken ct)
    {
        var v = await Query().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (v is null) return NotFound();
        v.Outcome = req.Outcome;
        if (req.Note is not null) v.Note = req.Note;
        await db.SaveChangesAsync(ct);
        return v.ToResponse();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var v = await Query().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (v is null) return NotFound();
        db.Viewings.Remove(v);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private IQueryable<Viewing> Query()
    {
        var visible = VisibleCustomers(db).Select(c => c.Id);
        return db.Viewings.Include(v => v.Customer).Include(v => v.Property).Where(v => visible.Contains(v.CustomerId));
    }

    private async Task<ActionResult?> Apply(Viewing v, ViewingRequest req, CancellationToken ct)
    {
        var customer = await VisibleCustomers(db).FirstOrDefaultAsync(c => c.Id == req.CustomerId, ct);
        var property = await OfficeProperties(db).FirstOrDefaultAsync(p => p.Id == req.PropertyId, ct);
        if (customer is null || property is null)
            return BadRequest(new { message = "Müşteri veya portföy bulunamadı." });

        v.CustomerId = customer.Id;
        v.Customer = customer;
        v.PropertyId = property.Id;
        v.Property = property;
        v.StartAt = req.StartAt.UtcDateTime;
        v.ReminderMinutes = req.ReminderMinutes;
        v.Note = req.Note;
        return null;
    }
}
