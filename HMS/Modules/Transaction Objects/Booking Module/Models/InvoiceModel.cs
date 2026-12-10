using HMS.Models.BaseObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HMS.Modules.Transaction_Objects
{
    public enum InvoiceKind
    {
        Room,     // the stay itself: one per booking
        Charges   // extra charges of ONE type (restaurant, damage, ...): its own series, SAC and GST rate
    }

    // A GST tax invoice for a booking.
    // Everything is COPIED in when the invoice is issued, so later edits to the customer,
    // room, hotel details or GST settings never change an invoice that was already given out.
    // Invoices are never edited or deleted.
    public class InvoiceModel : BaseObject
    {
        public InvoiceKind Kind { get; set; } = InvoiceKind.Room;

        // e.g. "INV/26-27/00001" (room) or "RST/26-27/00001" (restaurant):
        // consecutive within its series and financial year, max 16 characters (GST rule 46)
        public string InvoiceNumber { get; set; } = string.Empty;
        public string Series { get; set; } = string.Empty;          // "INV", "RST", "DMG"
        public string FinancialYear { get; set; } = string.Empty;   // "2026-27"
        public int Sequence { get; set; }                            // 1, 2, 3... per series and financial year
        public DateOnly InvoiceDate { get; set; }

        // Charges invoices: the charge type billed (lines are the ChargeModel rows with this InvoiceId)
        public string? ChargeTypeCode { get; set; }

        public int? BookingId { get; set; }                         // null for a walk-in restaurant bill
        public BookingModel? Booking { get; set; }

        // Supplier (the hotel)
        public string HotelName { get; set; } = string.Empty;
        public string? HotelAddress { get; set; }
        public string HotelGstin { get; set; } = string.Empty;
        public string HotelStateName { get; set; } = string.Empty;
        public string HotelStateCode { get; set; } = string.Empty;

        // Recipient (the guest, or their company for B2B)
        public int? CustomerId { get; set; }                        // null for a walk-in restaurant guest
        public string BillToName { get; set; } = string.Empty;
        public string? BillToAddress { get; set; }
        public string? BillToPhone { get; set; }
        public string? BillToGstin { get; set; }                     // set = B2B invoice
        public bool IsB2B => !string.IsNullOrEmpty(BillToGstin);

        // Place of supply for accommodation = where the hotel is
        public string PlaceOfSupply { get; set; } = string.Empty;   // "Maharashtra (27)"

        // The single line: the stay
        public string Description { get; set; } = string.Empty;     // "Room 402 (Bedroom) 03-Dec-2026 to 05-Dec-2026"
        public string SacCode { get; set; } = string.Empty;          // 996311 = hotel room accommodation
        public int Nights { get; set; }
        public decimal RatePerNight { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public string? DiscountReason { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal AmountPaid { get; set; }

        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    }

    public class InvoiceConfiguration : IEntityTypeConfiguration<InvoiceModel>
    {
        public void Configure(EntityTypeBuilder<InvoiceModel> b)
        {
            b.ToTable("Invoices");

            b.Property(x => x.InvoiceNumber).IsRequired().HasMaxLength(16);
            b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(10);
            b.Property(x => x.Series).IsRequired().HasMaxLength(5);
            b.Property(x => x.ChargeTypeCode).HasMaxLength(30);
            b.Property(x => x.FinancialYear).IsRequired().HasMaxLength(7);
            b.Property(x => x.InvoiceDate).HasColumnType("date");

            b.Property(x => x.HotelName).IsRequired().HasMaxLength(150);
            b.Property(x => x.HotelAddress).HasMaxLength(500);
            b.Property(x => x.HotelGstin).IsRequired().HasMaxLength(15);
            b.Property(x => x.HotelStateName).IsRequired().HasMaxLength(50);
            b.Property(x => x.HotelStateCode).IsRequired().HasMaxLength(2);

            b.Property(x => x.BillToName).IsRequired().HasMaxLength(150);
            b.Property(x => x.BillToAddress).HasMaxLength(500);
            b.Property(x => x.BillToPhone).HasMaxLength(20);
            b.Property(x => x.BillToGstin).HasMaxLength(15);
            b.Property(x => x.PlaceOfSupply).IsRequired().HasMaxLength(60);
            b.Ignore(x => x.IsB2B);

            b.Property(x => x.Description).IsRequired().HasMaxLength(300);
            b.Property(x => x.SacCode).IsRequired().HasMaxLength(8);
            b.Property(x => x.DiscountReason).HasMaxLength(200);
            foreach (var money in new[] { nameof(InvoiceModel.RatePerNight), nameof(InvoiceModel.Subtotal), nameof(InvoiceModel.DiscountAmount),
                                          nameof(InvoiceModel.TaxableAmount), nameof(InvoiceModel.CgstAmount), nameof(InvoiceModel.SgstAmount),
                                          nameof(InvoiceModel.TotalAmount), nameof(InvoiceModel.AmountPaid) })
                b.Property(money).HasPrecision(18, 2);
            b.Property(x => x.GstRatePercent).HasPrecision(5, 2);

            b.HasIndex(x => x.InvoiceNumber).IsUnique();
            b.HasIndex(x => new { x.Series, x.FinancialYear, x.Sequence }).IsUnique(); // no duplicate or reused numbers
            b.HasIndex(x => x.BookingId).IsUnique().HasFilter("[Kind] = 'Room'");      // one room invoice per booking
            b.HasIndex(x => x.InvoiceDate);

            b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
