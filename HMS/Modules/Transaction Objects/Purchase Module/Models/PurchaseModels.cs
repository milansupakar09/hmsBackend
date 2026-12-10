using HMS.Models.BaseObjects;
using HMS.Modules.Security_Objects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HMS.Modules.Purchase_Objects
{
    // A vendor the hotel buys from. Only bills from GST-registered suppliers (with a GSTIN) carry ITC.
    public class SupplierModel : BaseObject
    {
        public string Name { get; set; } = string.Empty;
        public string? Gstin { get; set; }
        public string StateCode { get; set; } = string.Empty;   // decides IGST (other state) vs CGST+SGST (same state)
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    }

    // What a purchase line is used for: decides how much of its GST can be claimed
    public enum ItcUsage
    {
        TaxableSupplies,   // used only for supplies taxed WITH ITC (rooms > Rs 7,500, halls, laundry...): full ITC
        NoItcSupplies,     // used only for supplies taxed WITHOUT ITC (5% rooms, restaurant, spa): ITC reversed
        Common,            // used for both (electricity, housekeeping, IT): Rule 42 share reversed each month
        Blocked            // section 17(5): food for staff, motor vehicles, club membership, personal use... reversed
    }

    public enum PurchaseCategory
    {
        Inputs,            // goods
        InputServices,     // services
        CapitalGoods       // fixed assets
    }

    // A supplier's tax invoice received by the hotel
    public class PurchaseBillModel : BaseObject
    {
        public int SupplierId { get; set; }
        public SupplierModel Supplier { get; set; } = null!;

        public string BillNumber { get; set; } = string.Empty;   // the supplier's invoice number
        public DateOnly BillDate { get; set; }
        public string FinancialYear { get; set; } = string.Empty;

        // Copied when recorded: supplier in another state -> IGST
        public bool IsInterState { get; set; }
        public string? SupplierGstin { get; set; }

        public decimal TaxableAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }

        // ITC may be claimed only once the bill shows in GSTR-2B; this is the month it's claimed in (1st of month)
        public DateOnly? ItcClaimMonth { get; set; }

        // Section 16(2): unpaid after 180 days -> ITC reversed until paid
        public DateOnly? PaidDate { get; set; }

        public string? Notes { get; set; }

        public List<PurchaseLineModel> Lines { get; set; } = new();

        public int? CreatedByUserId { get; set; }
        public ApplicationUser? CreatedBy { get; set; }
        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;

        public DateOnly PaymentDeadline => BillDate.AddDays(180);
    }

    public class PurchaseLineModel : BaseObject
    {
        public int PurchaseBillId { get; set; }

        public string Description { get; set; } = string.Empty;
        public string HsnSac { get; set; } = string.Empty;
        public PurchaseCategory Category { get; set; }
        public ItcUsage Usage { get; set; }

        public decimal TaxableAmount { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
    }

    public class SupplierConfiguration : IEntityTypeConfiguration<SupplierModel>
    {
        public void Configure(EntityTypeBuilder<SupplierModel> b)
        {
            b.ToTable("Suppliers");
            b.Property(x => x.Name).IsRequired().HasMaxLength(150);
            b.Property(x => x.Gstin).HasMaxLength(15);
            b.Property(x => x.StateCode).IsRequired().HasMaxLength(2);
            b.Property(x => x.Address).HasMaxLength(500);
            b.Property(x => x.Phone).HasMaxLength(20);
            b.Property(x => x.Email).HasMaxLength(256);
            b.HasIndex(x => x.Gstin).IsUnique().HasFilter("[Gstin] IS NOT NULL");
        }
    }

    public class PurchaseBillConfiguration : IEntityTypeConfiguration<PurchaseBillModel>
    {
        public void Configure(EntityTypeBuilder<PurchaseBillModel> b)
        {
            b.ToTable("PurchaseBills");
            b.Property(x => x.BillNumber).IsRequired().HasMaxLength(30);
            b.Property(x => x.BillDate).HasColumnType("date");
            b.Property(x => x.FinancialYear).IsRequired().HasMaxLength(7);
            b.Property(x => x.SupplierGstin).HasMaxLength(15);
            b.Property(x => x.ItcClaimMonth).HasColumnType("date");
            b.Property(x => x.PaidDate).HasColumnType("date");
            b.Property(x => x.Notes).HasMaxLength(500);
            foreach (var p in new[] { nameof(PurchaseBillModel.TaxableAmount), nameof(PurchaseBillModel.IgstAmount),
                                      nameof(PurchaseBillModel.CgstAmount), nameof(PurchaseBillModel.SgstAmount), nameof(PurchaseBillModel.TotalAmount) })
                b.Property(p).HasPrecision(18, 2);
            b.Ignore(x => x.PaymentDeadline);

            b.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
            b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.PurchaseBillId).OnDelete(DeleteBehavior.Cascade);

            // A supplier can't send the same bill number twice in a financial year
            b.HasIndex(x => new { x.SupplierId, x.FinancialYear, x.BillNumber }).IsUnique();
            b.HasIndex(x => x.BillDate);
            b.HasIndex(x => x.ItcClaimMonth);
        }
    }

    public class PurchaseLineConfiguration : IEntityTypeConfiguration<PurchaseLineModel>
    {
        public void Configure(EntityTypeBuilder<PurchaseLineModel> b)
        {
            b.ToTable("PurchaseLines");
            b.Property(x => x.Description).IsRequired().HasMaxLength(200);
            b.Property(x => x.HsnSac).IsRequired().HasMaxLength(8);
            b.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.Usage).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.TaxableAmount).HasPrecision(18, 2);
            b.Property(x => x.GstRatePercent).HasPrecision(5, 2);
            b.Property(x => x.IgstAmount).HasPrecision(18, 2);
            b.Property(x => x.CgstAmount).HasPrecision(18, 2);
            b.Property(x => x.SgstAmount).HasPrecision(18, 2);
        }
    }
}
