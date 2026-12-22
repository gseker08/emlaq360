using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using EmlakCrm.Domain;
using Microsoft.IdentityModel.Tokens;

namespace EmlakCrm.Api.Services;

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "EmlakCrm";
    public int ExpiryDays { get; set; } = 7;
}

public class TokenService(JwtOptions options)
{
    public const string OfficeClaim = "office";
    public const string RoleClaim = "role";

    public (string Token, DateTime ExpiresAt) Create(User user)
    {
        var expires = DateTime.UtcNow.AddDays(options.ExpiryDays);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key));
        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Issuer,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(OfficeClaim, user.OfficeId.ToString()),
                new Claim(RoleClaim, user.Role.ToString())
            ],
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
