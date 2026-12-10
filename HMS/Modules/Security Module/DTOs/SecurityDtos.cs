using System.ComponentModel.DataAnnotations;

namespace HMS.Modules.Security_Objects.DTOs
{
    public class LoginRequestDto
    {
        [Required]
        public string Username { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;
    }

    public class LoginResponseDto
    {
        public string Token { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public string Username { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();

        // What the user can do right now; a front end can use this to show/hide buttons
        public List<string> Permissions { get; set; } = new();
    }

    public class CreateUserDto
    {
        [Required]
        [StringLength(50, MinimumLength = 3)]
        public string Username { get; set; } = string.Empty;

        [EmailAddress]
        public string? Email { get; set; }

        // Identity's password rules apply (see Program.cs)
        [Required]
        public string Password { get; set; } = string.Empty;

        // e.g. ["Receptionist"]
        [MinLength(1)]
        public List<string> Roles { get; set; } = new();
    }

    public class UpdateUserRolesDto
    {
        [MinLength(1)]
        public List<string> Roles { get; set; } = new();
    }

    // Signed-in user changes their own password
    public class ChangePasswordDto
    {
        [Required]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required]
        public string NewPassword { get; set; } = string.Empty;
    }

    // Admin sets a new password for a user
    public class ResetPasswordDto
    {
        [Required]
        public string NewPassword { get; set; } = string.Empty;
    }

    public class UserResponseDto
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string? Email { get; set; }
        public bool IsActive { get; set; }
        public bool IsLockedOut { get; set; }
        public DateTime CreatedOn { get; set; }
        public List<string> Roles { get; set; } = new();
    }

    public static class UserMappings
    {
        public static UserResponseDto ToResponse(this ApplicationUser user, IEnumerable<string> roles) => new()
        {
            Id = user.Id,
            Username = user.UserName ?? string.Empty,
            Email = user.Email,
            IsActive = user.IsActive,
            IsLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.UtcNow,
            CreatedOn = user.CreatedOn,
            Roles = roles.OrderBy(r => r).ToList()
        };
    }
}
