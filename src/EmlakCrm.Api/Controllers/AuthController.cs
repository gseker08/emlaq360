using EmlakCrm.Api.Contracts;
using EmlakCrm.Contracts;
using EmlakCrm.Api.Services;
using EmlakCrm.Domain;
using EmlakCrm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmlakCrm.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("auth")]
public class AuthController(AppDbContext db, TokenService tokens, IPasswordHasher<User> hasher) : ControllerBase
{
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            return Conflict(new { message = "Bu e-posta ile kayıtlı bir hesap var." });

        var user = new User { Email = email, FullName = req.FullName.Trim(), Phone = req.Phone };
        user.PasswordHash = hasher.HashPassword(user, req.Password);

        Office office;
        if (string.IsNullOrWhiteSpace(req.InviteCode))
        {
            var name = string.IsNullOrWhiteSpace(req.OfficeName) ? $"{user.FullName} Ofisi" : req.OfficeName.Trim();
            office = new Office { Name = name };
            db.Offices.Add(office);
            user.Role = UserRole.Manager;
        }
        else
        {
            var code = req.InviteCode.Trim().ToUpperInvariant();
            var invitation = await db.Invitations.FirstOrDefaultAsync(
                i => i.Code == code && i.Email == email && i.AcceptedAt == null, ct);
            if (invitation is null)
                return BadRequest(new { message = "Davet kodu geçersiz ya da bu e-posta için değil." });
            invitation.AcceptedAt = DateTime.UtcNow;
            office = await db.Offices.FirstAsync(o => o.Id == invitation.OfficeId, ct);
            user.Role = UserRole.Agent;
        }
        user.OfficeId = office.Id;
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return ToResponse(user, office);
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "E-posta veya şifre hatalı." });
        return ToResponse(user, await db.Offices.FirstAsync(o => o.Id == user.OfficeId, ct));
    }

    private AuthResponse ToResponse(User user, Office office)
    {
        var (token, expires) = tokens.Create(user);
        return new AuthResponse(token, expires, user.Id, user.FullName, office.Id, office.Name, user.Role);
    }
}
