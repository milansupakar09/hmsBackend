using HMS.Models.BaseObjects;
using HMS.Modules.Security_Objects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HMS.Modules.Transaction_Objects
{
    // An extra charge on a stay (restaurant / room service, damage, ...).
    // Each charge TYPE is billed on its own tax invoice with its own SAC code and GST rate,
    // separate from the room invoice. Type, SAC and rate are copied in when the charge is posted.
    public class ChargeModel : BaseObject
    {
        public int? BookingId { get; set; }                     // null: walk-in restaurant order paid on the spot
        public int? RestaurantOrderId { get; set; }             // set when the charge comes from a restaurant order
        public BookingModel? Booking { get; set; }

        public string TypeCode { get; set; } = string.Empty;   // "Restaurant", "Damage" (from appsettings Charges:Types)
        public string TypeName { get; set; } = string.Empty;   // "Restaurant / room service"
        public string SacCode { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty; // "Dinner - 2 thali, 1 lassi" / "Broken bedside lamp"
        public decimal Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }

        public decimal TaxableAmount { get; set; }               // Quantity x UnitPrice
        public decimal GstRatePercent { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }

        public DateOnly ChargeDate { get; set; }

        // Set once billed; invoiced charges can't be changed or deleted (use a credit note)
        public int? InvoiceId { get; set; }
        public InvoiceModel? Invoice { get; set; }

        public int? CreatedByUserId { get; set; }
        public ApplicationUser? CreatedBy { get; set; }
        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    }

    public class ChargeConfiguration : IEntityTypeConfiguration<ChargeModel>
    {
        public void Configure(EntityTypeBuilder<ChargeModel> b)
        {
            b.ToTable("Charges", t => t.HasCheckConstraint("CK_Charges_Quantity", "[Quantity] > 0"));

            b.Property(x => x.TypeCode).IsRequired().HasMaxLength(30);
            b.Property(x => x.TypeName).IsRequired().HasMaxLength(100);
            b.Property(x => x.SacCode).IsRequired().HasMaxLength(8);
            b.Property(x => x.Description).IsRequired().HasMaxLength(300);
            b.Property(x => x.Quantity).HasPrecision(10, 2);
            b.Property(x => x.UnitPrice).HasPrecision(18, 2);
            b.Property(x => x.TaxableAmount).HasPrecision(18, 2);
            b.Property(x => x.GstRatePercent).HasPrecision(5, 2);
            b.Property(x => x.CgstAmount).HasPrecision(18, 2);
            b.Property(x => x.SgstAmount).HasPrecision(18, 2);
            b.Property(x => x.TotalAmount).HasPrecision(18, 2);
            b.Property(x => x.ChargeDate).HasColumnType("date");

            b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);

            b.HasIndex(x => x.BookingId);
            b.HasIndex(x => x.InvoiceId);
            b.HasIndex(x => x.RestaurantOrderId);
            b.HasOne<Modules.Restaurant_Module.RestaurantOrderModel>().WithMany().HasForeignKey(x => x.RestaurantOrderId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
