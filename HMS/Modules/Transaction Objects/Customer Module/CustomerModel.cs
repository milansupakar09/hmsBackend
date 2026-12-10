using HMS.Models.BaseObjects;
using HMS.Modules.Security_Objects;

namespace HMS.Modules.Master_Objects.Customer_Objects
{
    public class CustomerModel: BaseObject
    {
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string PhoneNumber { get; set; } = string.Empty;
        public string? Address { get; set; }

        // Business guests: printed on GST invoices so they can claim input tax credit
        public string? CompanyName { get; set; }
        public string? Gstin { get; set; }

        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;

        // Optional login. null = walk-in / phone guest without an account.
        // One login belongs to at most one customer (unique index in CustomerConfiguration).
        public int? UserId { get; set; }
        public ApplicationUser? User { get; set; }
    }
}
