using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EmlakCrm.Api.Services;
using EmlakCrm.Domain;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmlakCrm.Api.Controllers;

/// <summary>
/// Erişim kuralları: danışman yalnızca kendisine atanmış müşterileri görür; portföyler ofis içinde
/// herkese açıktır ama yalnızca ekleyen danışman ya da yönetici değiştirebilir; yönetici ofisin tüm kayıtlarını görür.
/// </summary>
[ApiController]
[Authorize]
public abstract class ApiControllerBase : ControllerBase
{
    protected Guid UserId => Guid.Parse(
        User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    protected Guid OfficeId => Guid.Parse(User.FindFirstValue(TokenService.OfficeClaim)!);

    protected bool IsManager => User.FindFirstValue(TokenService.RoleClaim) == nameof(UserRole.Manager);

    protected IQueryable<Customer> VisibleCustomers(AppDbContext db)
    {
        var (officeId, userId, isManager) = (OfficeId, UserId, IsManager);
        return db.Customers.Where(c => c.OfficeId == officeId && (isManager || c.UserId == userId));
    }

    protected IQueryable<Property> OfficeProperties(AppDbContext db)
    {
        var officeId = OfficeId;
        return db.Properties.Where(p => p.OfficeId == officeId);
    }

    protected bool CanEdit(Property p) => IsManager || p.UserId == UserId;

    protected ObjectResult Forbidden(string message) =>
        StatusCode(StatusCodes.Status403Forbidden, new { message });
}
