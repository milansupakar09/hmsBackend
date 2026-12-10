using HMS.Modules.Security_Objects.DTOs;

namespace HMS.Services
{
    public interface IUserService
    {
        // Result is null and Error is set when login fails (wrong password, inactive, locked out).
        Task<(LoginResponseDto? Result, string? Error)> LoginAsync(LoginRequestDto request);

        Task<List<UserResponseDto>> GetAllAsync(CancellationToken ct = default);

        Task<UserResponseDto?> GetByIdAsync(int id);

        // Throws ArgumentException with Identity's error messages (weak password, taken username, unknown role).
        Task<UserResponseDto> CreateAsync(CreateUserDto request);

        // Returns null when no user has this id. Throws ArgumentException for an unknown role.
        Task<UserResponseDto?> UpdateRolesAsync(int id, UpdateUserRolesDto request);

        // Returns false when no user has this id.
        Task<bool> SetActiveAsync(int id, bool isActive);

        // Returns false when no user has this id. Throws ArgumentException for a weak password.
        Task<bool> ResetPasswordAsync(int id, string newPassword);

        // Throws ArgumentException when the current password is wrong or the new one is weak.
        Task ChangePasswordAsync(int id, ChangePasswordDto request);

        // Clears a lockout caused by too many failed logins. Returns false when no user has this id.
        Task<bool> UnlockAsync(int id);
    }
}
