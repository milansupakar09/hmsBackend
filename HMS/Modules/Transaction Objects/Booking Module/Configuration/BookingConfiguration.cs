using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HMS.Modules.Transaction_Objects
{
    public class BookingConfiguration : IEntityTypeConfiguration<BookingModel>
    {
        public void Configure(EntityTypeBuilder<BookingModel> b)
        {
            b.ToTable("Bookings", t =>
            {
                t.HasCheckConstraint("CK_Bookings_Dates", "[CheckOut] > [CheckIn]");
                t.HasCheckConstraint("CK_Bookings_Guests", "[Guests] > 0");
            });

            b.Property(x => x.CheckIn).HasColumnType("date");
            b.Property(x => x.CheckOut).HasColumnType("date");
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20); // readable in the DB
            b.Property(x => x.Notes).HasMaxLength(500);
            b.Ignore(x => x.Nights);
            b.Ignore(x => x.Balance);
            b.Ignore(x => x.PaymentStatus);
            b.Ignore(x => x.Subtotal);
            b.Ignore(x => x.TaxableAmount);
            b.Ignore(x => x.NetTotal);
            b.Property(x => x.CreditedAmount).HasPrecision(18, 2);
            b.Property(x => x.DebitedAmount).HasPrecision(18, 2);
            b.Property(x => x.ChargesAmount).HasPrecision(18, 2);

            b.Property(x => x.DiscountType).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.DiscountValue).HasPrecision(18, 2);
            b.Property(x => x.DiscountReason).HasMaxLength(200);
            b.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            b.Property(x => x.GstRatePercent).HasPrecision(5, 2);
            b.Property(x => x.CgstAmount).HasPrecision(18, 2);
            b.Property(x => x.SgstAmount).HasPrecision(18, 2);

            b.Property(x => x.RatePerNight).HasPrecision(18, 2);
            b.Property(x => x.TotalAmount).HasPrecision(18, 2);
            b.Property(x => x.AmountPaid).HasPrecision(18, 2);

            // Restrict: a customer or room with bookings can't be deleted (history is kept)
            b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);

            // Speeds up the "is this room free for these dates?" check
            b.HasIndex(x => new { x.RoomId, x.CheckIn, x.CheckOut });
            b.HasIndex(x => x.CustomerId);
        }
    }

    public class PaymentConfiguration : IEntityTypeConfiguration<PaymentModel>
    {
        public void Configure(EntityTypeBuilder<PaymentModel> b)
        {
            b.ToTable("Payments", t => t.HasCheckConstraint("CK_Payments_Amount", "[Amount] > 0"));

            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.Method).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.Reference).HasMaxLength(100);
            b.Property(x => x.Notes).HasMaxLength(500);

            // Restrict: a booking with payments can't be deleted
            b.HasOne(x => x.Booking).WithMany(x => x.Payments).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.RecordedBy).WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.SetNull);

            b.HasIndex(x => x.BookingId);
            b.HasIndex(x => x.PaidOn); // daily collection reports
        }
    }
}
