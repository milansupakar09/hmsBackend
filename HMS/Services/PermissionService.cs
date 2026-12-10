using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HMS.Services
{
    public class PermissionService : IPermissionService
    {
        private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(10);

        private readonly IDbContextService _db;
        private readonly IMemoryCache _cache;

        public PermissionService(IDbContextService db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        public async Task<HashSet<string>> GetPermissionsForRolesAsync(IEnumerable<string> roleNames, CancellationToken ct = default)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var roleName in roleNames.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var permissions = await _cache.GetOrCreateAsync(CacheKey(roleName), async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = CacheFor;

                    // Identity stores role names upper-cased in NormalizedName
                    var normalized = roleName.ToUpperInvariant();
                    return await _db.RolePermissions
                        .Where(rp => rp.Role.NormalizedName == normalized && rp.Role.IsActive)
                        .Select(rp => rp.Permission.Name)
                        .ToListAsync(ct);
                });

                result.UnionWith(permissions ?? new List<string>());
            }

            return result;
        }

        public void Invalidate(string roleName) => _cache.Remove(CacheKey(roleName));

        private static string CacheKey(string roleName) => "role-permissions:" + roleName.ToUpperInvariant();
    }
}
