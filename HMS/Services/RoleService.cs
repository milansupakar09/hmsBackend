using HMS.Modules.Security_Objects;
using HMS.Modules.Security_Objects.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HMS.Services
{
    public class RoleService : IRoleService
    {
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IDbContextService _db;
        private readonly IPermissionService _permissionService;
        private readonly ILoggerService<RoleService> _logger;

        public RoleService(
            RoleManager<ApplicationRole> roleManager,
            UserManager<ApplicationUser> userManager,
            IDbContextService db,
            IPermissionService permissionService,
            ILoggerService<RoleService> logger)
        {
            _roleManager = roleManager;
            _userManager = userManager;
            _db = db;
            _permissionService = permissionService;
            _logger = logger;
        }

        public async Task<List<RoleResponseDto>> GetAllAsync(CancellationToken ct = default)
        {
            var roles = await RolesWithPermissions().AsNoTracking().OrderBy(r => r.Name).ToListAsync(ct);
            var counts = await UserCountsAsync(ct);
            return roles.Select(r => r.ToResponse(counts.GetValueOrDefault(r.Id))).ToList();
        }

        public async Task<RoleResponseDto?> GetByIdAsync(int id, CancellationToken ct = default)
        {
            var role = await RolesWithPermissions().AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
            if (role is null) return null;

            var userCount = await _db.UserRoles.CountAsync(ur => ur.RoleId == id, ct);
            return role.ToResponse(userCount);
        }

        public async Task<List<PermissionDto>> GetAllPermissionsAsync(CancellationToken ct = default)
        {
            var permissions = await _db.Permissions.AsNoTracking()
                .OrderBy(p => p.Group).ThenBy(p => p.Name).ToListAsync(ct);
            return permissions.Select(p => p.ToDto()).ToList();
        }

        public async Task<RoleResponseDto> CreateAsync(CreateRoleDto request, CancellationToken ct = default)
        {
            var permissions = await ResolvePermissionsAsync(request.Permissions, ct);

            var role = new ApplicationRole(request.Name.Trim())
            {
                Description = request.Description
            };

            // Identity checks for a duplicate name ("Role name 'x' is already taken.")
            ThrowIfFailed(await _roleManager.CreateAsync(role));

            foreach (var permission in permissions)
                role.RolePermissions.Add(new RolePermissionModel { RoleId = role.Id, PermissionId = permission.Id, Permission = permission });
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation($"Role '{role.Name}' created with {permissions.Count} permission(s)");
            return role.ToResponse(0);
        }

        public async Task<RoleResponseDto?> UpdateAsync(int id, UpdateRoleDto request, CancellationToken ct = default)
        {
            var role = await RolesWithPermissions().FirstOrDefaultAsync(r => r.Id == id, ct);
            if (role is null) return null;

            var oldName = role.Name ?? string.Empty;
            var newName = request.Name.Trim();
            var renamed = !string.Equals(oldName, newName, StringComparison.Ordinal);

            if (role.IsSystem && (renamed || !request.IsActive))
                throw new InvalidOperationException($"'{oldName}' is a system role and can't be renamed or deactivated.");

            role.Name = newName;
            role.Description = request.Description;
            role.IsActive = request.IsActive;
            ThrowIfFailed(await _roleManager.UpdateAsync(role));

            _permissionService.Invalidate(oldName);
            _permissionService.Invalidate(newName);

            // Tokens carry the role NAME, so after a rename make those users log in again
            if (renamed)
                await RefreshUsersInRoleAsync(newName);

            _logger.LogInformation($"Role {id} updated ('{oldName}' -> '{newName}', active: {role.IsActive})");

            var userCount = await _db.UserRoles.CountAsync(ur => ur.RoleId == id, ct);
            return role.ToResponse(userCount);
        }

        public async Task<RoleResponseDto?> SetPermissionsAsync(int id, UpdateRolePermissionsDto request, CancellationToken ct = default)
        {
            var role = await RolesWithPermissions().FirstOrDefaultAsync(r => r.Id == id, ct);
            if (role is null) return null;

            if (role.IsSystem)
                throw new InvalidOperationException($"'{role.Name}' is a system role and always has every permission.");

            var wanted = await ResolvePermissionsAsync(request.Permissions, ct);

            foreach (var existing in role.RolePermissions.Where(rp => !wanted.Any(p => p.Id == rp.PermissionId)).ToList())
                role.RolePermissions.Remove(existing);

            foreach (var permission in wanted.Where(p => !role.RolePermissions.Any(rp => rp.PermissionId == p.Id)))
                role.RolePermissions.Add(new RolePermissionModel { RoleId = role.Id, PermissionId = permission.Id, Permission = permission });

            await _db.SaveChangesAsync(ct);

            // Takes effect on the next request; no need to log in again
            _permissionService.Invalidate(role.Name ?? string.Empty);

            _logger.LogInformation($"Permissions for role '{role.Name}' set to {string.Join(", ", wanted.Select(p => p.Name))}");

            var userCount = await _db.UserRoles.CountAsync(ur => ur.RoleId == id, ct);
            return role.ToResponse(userCount);
        }

        public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
        {
            var role = await _roleManager.FindByIdAsync(id.ToString());
            if (role is null) return false;

            if (role.IsSystem)
                throw new InvalidOperationException($"'{role.Name}' is a system role and can't be deleted.");

            var userCount = await _db.UserRoles.CountAsync(ur => ur.RoleId == id, ct);
            if (userCount > 0)
                throw new InvalidOperationException($"Role '{role.Name}' is assigned to {userCount} user(s). Change their roles first.");

            ThrowIfFailed(await _roleManager.DeleteAsync(role)); // RolePermissions rows are removed by cascade
            _permissionService.Invalidate(role.Name ?? string.Empty);

            _logger.LogInformation($"Role '{role.Name}' deleted");
            return true;
        }

        private IQueryable<ApplicationRole> RolesWithPermissions() =>
            _db.Roles.Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission);

        private async Task<Dictionary<int, int>> UserCountsAsync(CancellationToken ct) =>
            await _db.UserRoles.GroupBy(ur => ur.RoleId)
                .Select(g => new { RoleId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.RoleId, x => x.Count, ct);

        private async Task<List<PermissionModel>> ResolvePermissionsAsync(IEnumerable<string> names, CancellationToken ct)
        {
            var wanted = names.Select(n => n.Trim()).Where(n => n.Length > 0)
                              .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (wanted.Count == 0) return new List<PermissionModel>();

            var found = await _db.Permissions.Where(p => wanted.Contains(p.Name)).ToListAsync(ct);

            var unknown = wanted.Where(w => !found.Any(p => string.Equals(p.Name, w, StringComparison.OrdinalIgnoreCase))).ToList();
            if (unknown.Count > 0)
                throw new ArgumentException($"Unknown permission(s): {string.Join(", ", unknown)}. See GET /api/roles/permissions for the list.");

            return found;
        }

        private async Task RefreshUsersInRoleAsync(string roleName)
        {
            foreach (var user in await _userManager.GetUsersInRoleAsync(roleName))
                await _userManager.UpdateSecurityStampAsync(user);
        }

        private static void ThrowIfFailed(IdentityResult result)
        {
            if (!result.Succeeded)
                throw new ArgumentException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
