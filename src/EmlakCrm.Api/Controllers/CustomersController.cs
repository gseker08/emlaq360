using EmlakCrm.Api.Contracts;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;
using EmlakCrm.Infrastructure;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmlakCrm.Api.Controllers;

[Route("customers")]
public class CustomersController(AppDbContext db, MatchService matches) : ApiControllerBase
{
    [HttpGet]
    public async Task<List<CustomerResponse>> List(
        [FromQuery] string? search, [FromQuery] CustomerStatus? status,
        [FromQuery] bool? unassigned, [FromQuery] Guid? assignedTo, CancellationToken ct)
    {
        var q = VisibleCustomers(db).Include(c => c.Need).AsQueryable();
        if (unassigned == true) q = q.Where(c => c.UserId == null);
        if (assignedTo is not null) q = q.Where(c => c.UserId == assignedTo);
        if (status is not null) q = q.Where(c => c.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(c => c.FullName.ToLower().Contains(s) || c.Phone.Contains(s));
        }
        return (await q.OrderByDescending(c => c.CreatedAt).ToListAsync(ct)).Select(c => c.ToResponse()).ToList();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CustomerResponse>> Get(Guid id, CancellationToken ct)
    {
        var c = await Find(id, ct);
        return c is null ? NotFound() : c.ToResponse();
    }

    [HttpPost]
    public async Task<ActionResult<CustomerResponse>> Create(CustomerRequest req, CancellationToken ct)
    {
        var c = new Customer { OfficeId = OfficeId, UserId = UserId };
        Apply(c, req);
        db.Customers.Add(c);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = c.Id }, c.ToResponse());
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CustomerResponse>> Update(Guid id, CustomerRequest req, CancellationToken ct)
    {
        var c = await Find(id, ct);
        if (c is null) return NotFound();
        Apply(c, req);
        await db.SaveChangesAsync(ct);
        if (c.Need is not null) await matches.RecomputeForNeedAsync(c.Need.Id, ct);
        return c.ToResponse();
    }

    /// <summary>Müşteriyi tüm not, takip ve eşleşmeleriyle siler (KVKK silme talebi için de kullanılır).</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var c = await Find(id, ct);
        if (c is null) return NotFound();
        db.Customers.Remove(c);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/need")]
    public async Task<ActionResult<NeedResponse>> PutNeed(Guid id, NeedRequest req, CancellationToken ct)
    {
        if (req.MinPrice > req.MaxPrice || req.MinArea > req.MaxArea)
            return BadRequest(new { message = "Alt sınır üst sınırdan büyük olamaz." });

        var c = await Find(id, ct);
        if (c is null) return NotFound();

        var need = c.Need;
        if (need is null)
        {
            need = new CustomerNeed { CustomerId = c.Id };
            db.CustomerNeeds.Add(need);
        }
        need.ListingType = req.ListingType;
        need.PropertyType = req.PropertyType;
        need.City = req.City?.Trim();
        need.District = req.District?.Trim();
        need.MinPrice = req.MinPrice;
        need.MaxPrice = req.MaxPrice;
        need.MinRooms = req.MinRooms;
        need.MinArea = req.MinArea;
        need.MaxArea = req.MaxArea;
        await db.SaveChangesAsync(ct);
        await matches.RecomputeForNeedAsync(need.Id, ct);
        return need.ToResponse();
    }

    [HttpGet("{id:guid}/matches")]
    public async Task<ActionResult<List<MatchResponse>>> Matches(Guid id, CancellationToken ct)
    {
        if (!await VisibleCustomers(db).AnyAsync(c => c.Id == id, ct)) return NotFound();
        var list = await db.Matches
            .Include(m => m.Property).Include(m => m.CustomerNeed!.Customer)
            .Where(m => m.CustomerNeed!.CustomerId == id)
            .OrderByDescending(m => m.Score).ToListAsync(ct);
        return list.Select(m => m.ToResponse()).ToList();
    }

    [HttpGet("{id:guid}/notes")]
    public async Task<ActionResult<List<NoteResponse>>> Notes(Guid id, CancellationToken ct)
    {
        if (!await VisibleCustomers(db).AnyAsync(c => c.Id == id, ct)) return NotFound();
        return await db.Notes.Where(n => n.CustomerId == id).OrderByDescending(n => n.CreatedAt)
            .Select(n => new NoteResponse(n.Id, n.Text, n.CreatedAt)).ToListAsync(ct);
    }

    [HttpPost("{id:guid}/notes")]
    public async Task<ActionResult<NoteResponse>> AddNote(Guid id, NoteRequest req, CancellationToken ct)
    {
        if (!await VisibleCustomers(db).AnyAsync(c => c.Id == id, ct)) return NotFound();
        var note = new Note { CustomerId = id, Text = req.Text.Trim() };
        db.Notes.Add(note);
        await db.SaveChangesAsync(ct);
        return new NoteResponse(note.Id, note.Text, note.CreatedAt);
    }

    [HttpPost("{id:guid}/followups")]
    public async Task<ActionResult<FollowUpResponse>> AddFollowUp(Guid id, FollowUpRequest req, CancellationToken ct)
    {
        var c = await Find(id, ct);
        if (c is null) return NotFound();
        var f = new FollowUp { CustomerId = id, Customer = c, DueDate = req.DueDate.UtcDateTime, Text = req.Text.Trim() };
        db.FollowUps.Add(f);
        await db.SaveChangesAsync(ct);
        return f.ToResponse();
    }

    [HttpPost("{id:guid}/followups/{followUpId:guid}/done")]
    public async Task<IActionResult> CompleteFollowUp(Guid id, Guid followUpId, CancellationToken ct)
    {
        if (!await VisibleCustomers(db).AnyAsync(c => c.Id == id, ct)) return NotFound();
        var f = await db.FollowUps.FirstOrDefaultAsync(x => x.Id == followUpId && x.CustomerId == id, ct);
        if (f is null) return NotFound();
        f.IsDone = true;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private Task<Customer?> Find(Guid id, CancellationToken ct) =>
        VisibleCustomers(db).Include(c => c.Need).FirstOrDefaultAsync(c => c.Id == id, ct);

    private static void Apply(Customer c, CustomerRequest req)
    {
        c.FullName = req.FullName.Trim();
        c.Phone = req.Phone.Trim();
        c.Type = req.Type;
        c.Status = req.Status;
        c.Source = req.Source;
        if (req.KvkkConsent && !c.KvkkConsent) c.KvkkConsentDate = DateTime.UtcNow;
        if (!req.KvkkConsent) c.KvkkConsentDate = null;
        c.KvkkConsent = req.KvkkConsent;
    }
}
