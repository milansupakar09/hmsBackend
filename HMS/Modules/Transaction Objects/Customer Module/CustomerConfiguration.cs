using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HMS.Modules.Master_Objects.Customer_Objects
{
    public class CustomerConfiguration : IEntityTypeConfiguration<CustomerModel>
    {
        public void Configure(EntityTypeBuilder<CustomerModel> b)
        {
            b.ToTable("Customers");

            b.Property(c => c.Name).IsRequired().HasMaxLength(100);
            b.Property(c => c.Email).HasMaxLength(256);
            b.Property(c => c.PhoneNumber).IsRequired().HasMaxLength(20);
            b.Property(c => c.Address).HasMaxLength(500);
            b.Property(c => c.CompanyName).HasMaxLength(150);
            b.Property(c => c.Gstin).HasMaxLength(15);
            b.HasIndex(c => c.PhoneNumber); // front desk looks guests up by phone

            // Customer 0..1 ---- 1 ApplicationUser
            b.HasOne(c => c.User)
             .WithOne(u => u.Customer)
             .HasForeignKey<CustomerModel>(c => c.UserId)
             .OnDelete(DeleteBehavior.SetNull); // deleting a login keeps the guest record

            // One login -> one customer; many customers may have no login
            b.HasIndex(c => c.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL");
        }
    }
}
