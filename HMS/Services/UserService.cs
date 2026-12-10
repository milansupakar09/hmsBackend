using HMS.Modules.Security_Objects;
using HMS.Modules.Security_Objects.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HMS.Services
{
    public class UserService : IUserService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ITokenService _tokenService;
        private readonly IPermissionService _permissionService;
        private readonly ILoggerService<UserService> _logger;

        public UserService(
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            SignInManager<ApplicationUser> signInManager,
            ITokenService tokenService,
            IPermissionService permissionService,
            ILoggerService<UserService> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _signInManager = signInManager;
            _tokenService = tokenService;
            _permissionService = permissionService;
            _logger = logger;
        }

        public async Task<(LoginResponseDto? Result, string? Error)> LoginAsync(LoginRequestDto request)
        {
            const string invalid = "Invalid username or password.";

            var user = await _userManager.FindByNameAsync(request.Username);
            if (user is null || !user.IsActive)
            {
                _logger.LogWarning($"Failed login for '{request.Username}'");
                return (null, invalid);
            }

            // Checks the password and counts failed attempts toward lockout (no cookie is issued)
            var check = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
            if (check.IsLockedOut)
            {
                _logger.LogWarning($"Locked out user '{request.Username}' tried to log in");
                return (null, "Account is locked because of too many failed attempts. Try again later.");
            }
            if (!check.Succeeded)
            {
                _logger.LogWarning($"Failed login for '{request.Username}'");
                return (null, invalid);
            }

            var roles = await _userManager.GetRolesAsync(user);
            var (token, expiresAt) = _tokenService.CreateToken(user, roles);
            var permissions = await _permissionService.GetPermissionsForRolesAsync(roles);

            return (new LoginResponseDto
            {
                Token = token,
                ExpiresAt = expiresAt,
                Username = user.UserName ?? string.Empty,
                Roles = roles.ToList(),
                Permissions = permissions.OrderBy(p => p).ToList()
            }, null);
        }

        public async Task<List<UserResponseDto>> GetAllAsync(CancellationToken ct = default)
        {
            var users = await _userManager.Users.AsNoTracking().OrderBy(u => u.UserName).ToListAsync(ct);

            var result = new List<UserResponseDto>();
            foreach (var user in users)
                result.Add(user.ToResponse(await _userManager.GetRolesAsync(user)));
            return result;
        }

        public async Task<UserResponseDto?> GetByIdAsync(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            return user is null ? null : user.ToResponse(await _userManager.GetRolesAsync(user));
        }

        public async Task<UserResponseDto> CreateAsync(CreateUserDto request)
        {
            var roles = await ValidateRolesAsync(request.Roles);

            var user = new ApplicationUser
            {
                UserName = request.Username,
                Email = request.Email
            };

            // Hashes the password and checks Identity's password/username rules
            ThrowIfFailed(await _userManager.CreateAsync(user, request.Password));
            ThrowIfFailed(await _userManager.AddToRolesAsync(user, roles));

            _logger.LogInformation($"User '{user.UserName}' created with roles {string.Join(", ", roles)}");
            return user.ToResponse(roles);
        }

        public async Task<UserResponseDto?> UpdateRolesAsync(int id, UpdateUserRolesDto request)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user is null) return null;

            var wanted = await ValidateRolesAsync(request.Roles);
            var current = await _userManager.GetRolesAsync(user);

            var toRemove = current.Except(wanted, StringComparer.OrdinalIgnoreCase).ToList();
            var toAdd = wanted.Except(current, StringComparer.OrdinalIgnoreCase).ToList();

            if (toRemove.Count > 0) ThrowIfFailed(await _userManager.RemoveFromRolesAsync(user, toRemove));
            if (toAdd.Count > 0) ThrowIfFailed(await _userManager.AddToRolesAsync(user, toAdd));

            // Invalidate tokens issued with the old roles
            await _userManager.UpdateSecurityStampAsync(user);

            _logger.LogInformation($"Roles for user {id} set to {string.Join(", ", wanted)}");
            return user.ToResponse(await _userManager.GetRolesAsync(user));
        }

        public async Task<bool> SetActiveAsync(int id, bool isActive)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user is null) return false;

            user.IsActive = isActive;
            ThrowIfFailed(await _userManager.UpdateAsync(user));

            // Signs the user out everywhere when deactivated
            await _userManager.UpdateSecurityStampAsync(user);

            _logger.LogInformation($"User {id} {(isActive ? "activated" : "deactivated")}");
            return true;
        }

        public async Task<bool> ResetPasswordAsync(int id, string newPassword)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user is null) return false;

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            ThrowIfFailed(await _userManager.ResetPasswordAsync(user, token, newPassword)); // also rotates the security stamp

            _logger.LogInformation($"Password reset for user {id}");
            return true;
        }

        public async Task ChangePasswordAsync(int id, ChangePasswordDto request)
        {
            var user = await _userManager.FindByIdAsync(id.ToString())
                       ?? throw new ArgumentException("User not found.");

            ThrowIfFailed(await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword));
            _logger.LogInformation($"User {id} changed their password");
        }

        public async Task<bool> UnlockAsync(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user is null) return false;

            ThrowIfFailed(await _userManager.SetLockoutEndDateAsync(user, null));
            ThrowIfFailed(await _userManager.ResetAccessFailedCountAsync(user));
            return true;
        }

        // Returns the role names exactly as stored, or throws for unknown or inactive ones
        private async Task<List<string>> ValidateRolesAsync(IEnumerable<string> names)
        {
            var wanted = names.Select(n => n.Trim()).Where(n => n.Length > 0)
                              .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (wanted.Count == 0)
                throw new ArgumentException("At least one role is required.");

            var result = new List<string>();
            var unknown = new List<string>();
            foreach (var name in wanted)
            {
                var role = await _roleManager.FindByNameAsync(name);
                if (role?.Name is null || !role.IsActive) unknown.Add(name);
                else result.Add(role.Name);
            }

            if (unknown.Count > 0)
            {
                var valid = await _roleManager.Roles.Where(r => r.IsActive).OrderBy(r => r.Name).Select(r => r.Name).ToListAsync();
                throw new ArgumentException($"Unknown or inactive role(s): {string.Join(", ", unknown)}. Valid roles: {string.Join(", ", valid)}.");
            }

            return result;
        }

        private static void ThrowIfFailed(IdentityResult result)
        {
            if (!result.Succeeded)
                throw new ArgumentException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
