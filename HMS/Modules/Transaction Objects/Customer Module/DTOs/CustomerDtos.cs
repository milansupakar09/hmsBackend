using System.ComponentModel.DataAnnotations;

namespace HMS.Modules.Master_Objects.Customer_Objects.DTOs
{
    // Body for PUT (and the base of POST)
    public class CustomerRequestDto
    {
        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        [EmailAddress]
        [StringLength(256)]
        public string? Email { get; set; }

        [Required]
        [Phone]
        [StringLength(20)]
        public string PhoneNumber { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Address { get; set; }

        // For business guests; shown on GST invoices
        [StringLength(150)]
        public string? CompanyName { get; set; }

        // 15 characters, e.g. 27ABCDE1234F1Z5
        [RegularExpression(GstinFormat.Pattern, ErrorMessage = GstinFormat.Message)]
        public string? Gstin { get; set; }
    }

    public static class GstinFormat
    {
        // 2-digit state code, 10-char PAN, entity number, 'Z', check character
        public const string Pattern = "^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$";
        public const string Message = "GSTIN must be 15 characters like 27ABCDE1234F1Z5 (capital letters).";
    }

    // Body for POST api/customers. Leave Login out for walk-in guests.
    public class CreateCustomerDto : CustomerRequestDto
    {
        public CustomerLoginDto? Login { get; set; }
    }

    // Username + password for a customer's login (Identity's password rules apply)
    public class CustomerLoginDto
    {
        [Required]
        [StringLength(50, MinimumLength = 3)]
        public string Username { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;
    }

    public class CustomerResponseDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string PhoneNumber { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? CompanyName { get; set; }
        public string? Gstin { get; set; }
        public DateTime CreatedOn { get; set; }

        // Login details (null / false for guests without an account)
        public int? UserId { get; set; }
        public string? Username { get; set; }
        public bool HasLogin => UserId.HasValue;
    }

    public static class CustomerMappings
    {
        // Load the customer with .Include(c => c.User) so Username is filled
        public static CustomerResponseDto ToResponse(this CustomerModel c) => new()
        {
            Id = c.Id,
            Name = c.Name,
            Email = c.Email,
            PhoneNumber = c.PhoneNumber,
            Address = c.Address,
            CompanyName = c.CompanyName,
            Gstin = c.Gstin,
            CreatedOn = c.CreatedOn,
            UserId = c.UserId,
            Username = c.User?.UserName
        };

        public static void ApplyTo(this CustomerRequestDto dto, CustomerModel c)
        {
            c.Name = dto.Name.Trim();
            c.Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim();
            c.PhoneNumber = dto.PhoneNumber.Trim();
            c.Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim();
            c.CompanyName = string.IsNullOrWhiteSpace(dto.CompanyName) ? null : dto.CompanyName.Trim();
            c.Gstin = string.IsNullOrWhiteSpace(dto.Gstin) ? null : dto.Gstin.Trim();
        }
    }
}
