using EmlakCrm.Api.Contracts;
using EmlakCrm.Contracts;
using EmlakCrm.Api.Services;
using EmlakCrm.Domain;
using EmlakCrm.Infrastructure;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmlakCrm.Api.Controllers;

[Route("properties/{propertyId:guid}/photos")]
public class PropertyPhotosController(AppDbContext db, IFileStorage storage) : ApiControllerBase
{
    public const long MaxFileSize = 10 * 1024 * 1024;
    public const int MaxPhotosPerProperty = 30;

    [HttpGet]
    public async Task<ActionResult<List<PhotoResponse>>> List(Guid propertyId, CancellationToken ct)
    {
        if (!await CanView(propertyId, ct)) return NotFound();
        var photos = await db.PropertyPhotos.Where(p => p.PropertyId == propertyId)
            .OrderBy(p => p.SortOrder).ToListAsync(ct);
        return photos.Select(p => p.ToResponse()).ToList();
    }

    /// <summary>JPEG, PNG veya WebP yükler (en çok 10 MB). Form alanı adı: <c>file</c>.</summary>
    [HttpPost]
    [RequestSizeLimit(MaxFileSize + 64 * 1024)]
    public async Task<ActionResult<PhotoResponse>> Upload(Guid propertyId, IFormFile file, CancellationToken ct)
    {
        if (!await OwnsProperty(propertyId, ct)) return NotFound();
        if (file.Length == 0) return BadRequest(new { message = "Dosya boş." });
        if (file.Length > MaxFileSize) return BadRequest(new { message = "Dosya 10 MB'tan büyük olamaz." });

        var existing = await db.PropertyPhotos.Where(p => p.PropertyId == propertyId)
            .Select(p => p.SortOrder).ToListAsync(ct);
        if (existing.Count >= MaxPhotosPerProperty)
            return BadRequest(new { message = $"Bir portföye en çok {MaxPhotosPerProperty} fotoğraf eklenebilir." });

        await using var stream = file.OpenReadStream();
        var header = new byte[12];
        var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        var type = ImageSniffer.Detect(header.AsSpan(0, read));
        if (type is null) return BadRequest(new { message = "Yalnızca JPEG, PNG veya WebP yüklenebilir." });
        stream.Position = 0;

        var photo = new PropertyPhoto
        {
            PropertyId = propertyId,
            ContentType = type.Value.ContentType,
            Size = file.Length,
            SortOrder = existing.Count == 0 ? 0 : existing.Max() + 1
        };
        photo.StorageKey = $"{propertyId:N}/{photo.Id:N}{type.Value.Extension}";

        await storage.SaveAsync(photo.StorageKey, stream, ct);
        try
        {
            db.PropertyPhotos.Add(photo);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            storage.Delete(photo.StorageKey);
            throw;
        }
        return CreatedAtAction(nameof(Download), new { propertyId, photoId = photo.Id }, photo.ToResponse());
    }

    [HttpGet("{photoId:guid}")]
    public async Task<IActionResult> Download(Guid propertyId, Guid photoId, CancellationToken ct)
    {
        var photo = await Find(propertyId, photoId, ct);
        if (photo is null) return NotFound();
        var stream = storage.OpenRead(photo.StorageKey);
        if (stream is null) return NotFound();
        Response.Headers.CacheControl = "private, max-age=86400";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(stream, photo.ContentType);
    }

    [HttpDelete("{photoId:guid}")]
    public async Task<IActionResult> Delete(Guid propertyId, Guid photoId, CancellationToken ct)
    {
        var photo = await Find(propertyId, photoId, ct, forWrite: true);
        if (photo is null) return NotFound();
        db.PropertyPhotos.Remove(photo);
        await db.SaveChangesAsync(ct);
        storage.Delete(photo.StorageKey);
        return NoContent();
    }

    /// <summary>Fotoğrafları verilen sıraya dizer. Listede portföyün tüm fotoğrafları bulunmalıdır; ilki kapak olur.</summary>
    [HttpPut("order")]
    public async Task<ActionResult<List<PhotoResponse>>> Reorder(Guid propertyId, PhotoOrderRequest req, CancellationToken ct)
    {
        if (!await OwnsProperty(propertyId, ct)) return NotFound();
        var photos = await db.PropertyPhotos.Where(p => p.PropertyId == propertyId).ToListAsync(ct);
        if (req.PhotoIds.Count != photos.Count || req.PhotoIds.Distinct().Count() != photos.Count
            || photos.Any(p => !req.PhotoIds.Contains(p.Id)))
            return BadRequest(new { message = "Liste portföyün tüm fotoğraflarını birer kez içermelidir." });

        foreach (var p in photos) p.SortOrder = req.PhotoIds.IndexOf(p.Id);
        await db.SaveChangesAsync(ct);
        return photos.OrderBy(p => p.SortOrder).Select(p => p.ToResponse()).ToList();
    }

    /// <summary>Fotoğrafları ofisteki herkes görür.</summary>
    private Task<bool> CanView(Guid propertyId, CancellationToken ct) =>
        OfficeProperties(db).AnyAsync(p => p.Id == propertyId, ct);

    /// <summary>Fotoğrafları yalnızca portföyü ekleyen danışman veya yönetici değiştirir.</summary>
    private Task<bool> OwnsProperty(Guid propertyId, CancellationToken ct)
    {
        var (userId, isManager) = (UserId, IsManager);
        return OfficeProperties(db).AnyAsync(p => p.Id == propertyId && (isManager || p.UserId == userId), ct);
    }

    private async Task<PropertyPhoto?> Find(Guid propertyId, Guid photoId, CancellationToken ct, bool forWrite = false) =>
        await (forWrite ? OwnsProperty(propertyId, ct) : CanView(propertyId, ct))
            ? await db.PropertyPhotos.FirstOrDefaultAsync(p => p.Id == photoId && p.PropertyId == propertyId, ct)
            : null;
}
