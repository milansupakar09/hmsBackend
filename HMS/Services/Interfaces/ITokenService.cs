using HMS.Modules.Security_Objects;

namespace HMS.Services
{
    public interface ITokenService
    {
        (string Token, DateTime ExpiresAt) CreateToken(ApplicationUser user, IEnumerable<string> roles);
    }
}
