using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TravelCompanion.Application.Identity;

namespace TravelCompanion.Api.Authentication;

public sealed class JwtAccessTokenIssuer(IOptions<JwtSettings> settings, TimeProvider timeProvider) : IAccessTokenIssuer
{
    public IssuedAccessToken Issue(Guid userId, string email, bool emailVerified, string role)
    {
        var now = timeProvider.GetUtcNow();
        var expires = now.AddMinutes(settings.Value.AccessTokenMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Value.SigningKey));
        var token = new JwtSecurityToken(settings.Value.Issuer, settings.Value.Audience,
            [new(JwtRegisteredClaimNames.Sub, userId.ToString()), new(JwtRegisteredClaimNames.Email, email), new("email_verified", emailVerified.ToString().ToLowerInvariant()), new(ClaimTypes.Role, role)],
            now.UtcDateTime, expires.UtcDateTime, new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
