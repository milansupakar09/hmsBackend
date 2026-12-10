using HMS.Modules.Security_Objects.DTOs;

namespace HMS.Services
{
    // Errors: ArgumentException = bad input (400), InvalidOperationException = not allowed in current state (409).
    public interface IRoleService
    {
        Task<List<RoleResponseDto>> GetAllAsync(CancellationToken ct = default);

        Task<RoleResponseDto?> GetByIdAsync(int id, CancellationToken ct = default);

        Task<List<PermissionDto>> GetAllPermissionsAsync(CancellationToken ct = default);

        Task<RoleResponseDto> CreateAsync(CreateRoleDto request, CancellationToken ct = default);

        // Returns null when no role has this id.
        Task<RoleResponseDto?> UpdateAsync(int id, UpdateRoleDto request, CancellationToken ct = default);

        // Replaces the role's permissions. Returns null when no role has this id.
        Task<RoleResponseDto?> SetPermissionsAsync(int id, UpdateRolePermissionsDto request, CancellationToken ct = default);

        // Returns false when no role has this id. Throws InvalidOperationException if users still have the role.
        Task<bool> DeleteAsync(int id, CancellationToken ct = default);
    }
}
