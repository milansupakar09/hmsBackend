using HMS.Models.BaseObjects;
using HMS.Modules.Security_Objects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HMS.Modules.Transaction_Objects
{
    // GST debit note (section 34(3)): raises the value of an invoice already issued,
    // e.g. charges found after check-out or an undercharge. Adds taxable value AND the GST on it,
    // at the invoice's GST rate. Debit notes are never edited or deleted.
    public class DebitNoteModel : BaseObject
    {
        // e.g. "DN/26-27/00001": its own consecutive series per financial year
        public string DebitNoteNumber { get; set; } = string.Empty;
        public string FinancialYear { get; set; } = string.Empty;
        public int Sequence { get; set; }
        public DateOnly DebitNoteDate { get; set; }

        // The invoice being increased (its frozen supplier/recipient details are reused for printing)
        public int InvoiceId { get; set; }
        public InvoiceModel Invoice { get; set; } = null!;
        public int BookingId { get; set; }

        public string Reason { get; set; } = string.Empty;

        public decimal TaxableAmount { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }    // taxable + GST

        public int? CreatedByUserId { get; set; }
        public ApplicationUser? CreatedBy { get; set; }
        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    }

    public class DebitNoteConfiguration : IEntityTypeConfiguration<DebitNoteModel>
    {
        public void Configure(EntityTypeBuilder<DebitNoteModel> b)
        {
            b.ToTable("DebitNotes", t => t.HasCheckConstraint("CK_DebitNotes_Total", "[TotalAmount] > 0"));

            b.Property(x => x.DebitNoteNumber).IsRequired().HasMaxLength(16);
            b.Property(x => x.FinancialYear).IsRequired().HasMaxLength(7);
            b.Property(x => x.DebitNoteDate).HasColumnType("date");
            b.Property(x => x.Reason).IsRequired().HasMaxLength(300);

            b.Property(x => x.TaxableAmount).HasPrecision(18, 2);
            b.Property(x => x.GstRatePercent).HasPrecision(5, 2);
            b.Property(x => x.CgstAmount).HasPrecision(18, 2);
            b.Property(x => x.SgstAmount).HasPrecision(18, 2);
            b.Property(x => x.TotalAmount).HasPrecision(18, 2);

            b.HasIndex(x => x.DebitNoteNumber).IsUnique();
            b.HasIndex(x => new { x.FinancialYear, x.Sequence }).IsUnique();
            b.HasIndex(x => x.InvoiceId);
            b.HasIndex(x => x.DebitNoteDate);

            b.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
        }
    }
}
