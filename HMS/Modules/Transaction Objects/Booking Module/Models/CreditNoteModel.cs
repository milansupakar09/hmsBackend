using HMS.Models.BaseObjects;
using HMS.Modules.Security_Objects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HMS.Modules.Transaction_Objects
{
    // GST credit note (section 34): reduces the value of an invoice already issued,
    // e.g. a goodwill refund after a complaint. It reverses taxable value AND the GST on it.
    // (Returning money the guest paid on top of the invoice total is a plain refund; no credit note needed.)
    // Credit notes are never edited or deleted.
    public class CreditNoteModel : BaseObject
    {
        // e.g. "CN/26-27/00001": its own consecutive series per financial year
        public string CreditNoteNumber { get; set; } = string.Empty;
        public string FinancialYear { get; set; } = string.Empty;
        public int Sequence { get; set; }
        public DateOnly CreditNoteDate { get; set; }

        // The invoice being reduced (its frozen supplier/recipient details are reused for printing)
        public int InvoiceId { get; set; }
        public InvoiceModel Invoice { get; set; } = null!;
        public int BookingId { get; set; }

        public string Reason { get; set; } = string.Empty;

        // Same GST rate as the original invoice
        public decimal TaxableAmount { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }    // taxable + GST

        public int? CreatedByUserId { get; set; }
        public ApplicationUser? CreatedBy { get; set; }
        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    }

    public class CreditNoteConfiguration : IEntityTypeConfiguration<CreditNoteModel>
    {
        public void Configure(EntityTypeBuilder<CreditNoteModel> b)
        {
            b.ToTable("CreditNotes", t => t.HasCheckConstraint("CK_CreditNotes_Total", "[TotalAmount] > 0"));

            b.Property(x => x.CreditNoteNumber).IsRequired().HasMaxLength(16);
            b.Property(x => x.FinancialYear).IsRequired().HasMaxLength(7);
            b.Property(x => x.CreditNoteDate).HasColumnType("date");
            b.Property(x => x.Reason).IsRequired().HasMaxLength(300);

            b.Property(x => x.TaxableAmount).HasPrecision(18, 2);
            b.Property(x => x.GstRatePercent).HasPrecision(5, 2);
            b.Property(x => x.CgstAmount).HasPrecision(18, 2);
            b.Property(x => x.SgstAmount).HasPrecision(18, 2);
            b.Property(x => x.TotalAmount).HasPrecision(18, 2);

            b.HasIndex(x => x.CreditNoteNumber).IsUnique();
            b.HasIndex(x => new { x.FinancialYear, x.Sequence }).IsUnique();
            b.HasIndex(x => x.InvoiceId);
            b.HasIndex(x => x.CreditNoteDate);

            b.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
        }
    }
}
