using HMS.Models.BaseObjects;
using Microsoft.AspNetCore.Identity;

namespace HMS.Modules.Security_Objects
{
    // ASP.NET Identity user with int keys (matches BaseObject.Id).
    // Identity already provides UserName, Email, PasswordHash, SecurityStamp, lockout, etc.
    public class ApplicationUser : IdentityUser<int>
    {
        public bool IsActive { get; set; } = true;

        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;

        // Set when this login belongs to a hotel guest (null for staff)
        public Master_Objects.Customer_Objects.CustomerModel? Customer { get; set; }
    }

    // Row in AspNetRoles. Admins create and edit roles through /api/roles.
    public class ApplicationRole : IdentityRole<int>
    {
        public ApplicationRole() { }

        public ApplicationRole(string roleName) : base(roleName) { }

        public string? Description { get; set; }

        // Inactive roles grant no permissions and can't be assigned to users
        public bool IsActive { get; set; } = true;

        // System roles (Admin) can't be renamed, deactivated, deleted or have permissions changed
        public bool IsSystem { get; set; }

        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;

        public ICollection<RolePermissionModel> RolePermissions { get; set; } = new List<RolePermissionModel>();
    }

    // Row in the Permissions table. Rows are synced from Permissions.All at startup.
    public class PermissionModel : BaseObject
    {
        public string Name { get; set; } = string.Empty;   // e.g. "Rooms.Create"

        public string Group { get; set; } = string.Empty;  // e.g. "Rooms"

        public string? Description { get; set; }

        public ICollection<RolePermissionModel> RolePermissions { get; set; } = new List<RolePermissionModel>();
    }

    // Join table: which permissions each role has
    public class RolePermissionModel
    {
        public int RoleId { get; set; }
        public ApplicationRole Role { get; set; } = null!;

        public int PermissionId { get; set; }
        public PermissionModel Permission { get; set; } = null!;
    }
}
