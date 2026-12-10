using System.ComponentModel.DataAnnotations;

namespace HMS.Modules.Security_Objects.DTOs
{
    public class PermissionDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Group { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    public class RoleResponseDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public bool IsSystem { get; set; }
        public int UserCount { get; set; }
        public List<string> Permissions { get; set; } = new();
    }

    public class CreateRoleDto
    {
        [Required]
        [StringLength(50, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        [StringLength(250)]
        public string? Description { get; set; }

        // Permission names, e.g. ["Rooms.View", "Rooms.Update"]. Can be empty.
        public List<string> Permissions { get; set; } = new();
    }

    public class UpdateRoleDto
    {
        [Required]
        [StringLength(50, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        [StringLength(250)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class UpdateRolePermissionsDto
    {
        public List<string> Permissions { get; set; } = new();
    }

    public static class RoleMappings
    {
        public static RoleResponseDto ToResponse(this ApplicationRole role, int userCount) => new()
        {
            Id = role.Id,
            Name = role.Name ?? string.Empty,
            Description = role.Description,
            IsActive = role.IsActive,
            IsSystem = role.IsSystem,
            UserCount = userCount,
            Permissions = role.RolePermissions.Select(rp => rp.Permission.Name).OrderBy(n => n).ToList()
        };

        public static PermissionDto ToDto(this PermissionModel p) => new()
        {
            Id = p.Id,
            Name = p.Name,
            Group = p.Group,
            Description = p.Description
        };
    }
}
