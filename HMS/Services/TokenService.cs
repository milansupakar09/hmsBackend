using System.Security.Claims;
using System.Text;
using HMS.Modules.Security_Objects;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HMS.Services
{
    public class TokenService : ITokenService
    {
        // Claim names inside the token; Program.cs reads the same names back
        public const string RoleClaim = "role";
        public const string NameClaim = JwtRegisteredClaimNames.UniqueName;
        public const string UserIdClaim = JwtRegisteredClaimNames.Sub;

        // Identity's SecurityStamp at the time of login. When roles, password or
        // active status change, the stamp changes and older tokens stop working.
        public const string SecurityStampClaim = "sstamp";

        private readonly JwtSettings _settings;

        public TokenService(IOptions<JwtSettings> options)
        {
            _settings = options.Value;
        }

        public (string Token, DateTime ExpiresAt) CreateToken(ApplicationUser user, IEnumerable<string> roles)
        {
            var claims = new List<Claim>
            {
                new(UserIdClaim, user.Id.ToString()),
                new(NameClaim, user.UserName ?? string.Empty),
                new(SecurityStampClaim, user.SecurityStamp ?? string.Empty),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };
            claims.AddRange(roles.Select(r => new Claim(RoleClaim, r)));

            var expiresAt = DateTime.UtcNow.AddMinutes(_settings.ExpiryMinutes);
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Key));

            var descriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Issuer = _settings.Issuer,
                Audience = _settings.Audience,
                Expires = expiresAt,
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
            };

            var token = new JsonWebTokenHandler().CreateToken(descriptor);
            return (token, expiresAt);
        }
    }
}
