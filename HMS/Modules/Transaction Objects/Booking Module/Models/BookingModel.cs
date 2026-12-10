using HMS.Models.BaseObjects;
using HMS.Models.Business_Objects.Accomodation_Module;
using HMS.Modules.Master_Objects.Customer_Objects;

namespace HMS.Modules.Transaction_Objects
{
    // Confirmed -> CheckedIn -> CheckedOut
    // Confirmed -> Cancelled
    public enum BookingStatus
    {
        Confirmed,
        CheckedIn,
        CheckedOut,
        Cancelled
    }

    // A customer's stay in one room (any kind: bedroom, meeting hall, party hall, ...)
    public class BookingModel : BaseObject
    {
        public int CustomerId { get; set; }
        public CustomerModel Customer { get; set; } = null!;

        public int RoomId { get; set; }
        public RoomModel Room { get; set; } = null!;

        // Dates only: guest arrives on CheckIn and leaves on CheckOut (CheckOut > CheckIn)
        public DateOnly CheckIn { get; set; }
        public DateOnly CheckOut { get; set; }

        public int Guests { get; set; } = 1;

        public BookingStatus Status { get; set; } = BookingStatus.Confirmed;

        public string? Notes { get; set; }

        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
        public DateTime? CheckedInAt { get; set; }
        public DateTime? CheckedOutAt { get; set; }
        public DateTime? CancelledAt { get; set; }

        public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;

        // ---------- Money ----------

        // Room price copied when the booking was made (later price changes don't affect it)
        public decimal RatePerNight { get; set; }

        // RatePerNight x Nights, before discount and tax
        public decimal Subtotal => RatePerNight * Nights;

        // Discount given by staff with the Bookings.Discount permission
        public DiscountType DiscountType { get; set; } = DiscountType.None;
        public decimal DiscountValue { get; set; }      // percent (0-100) or amount, depending on DiscountType
        public string? DiscountReason { get; set; }
        public decimal DiscountAmount { get; set; }     // the discount in money

        public decimal TaxableAmount => TotalAmount - CgstAmount - SgstAmount;

        // GST (worked out by BookingPricing)
        public decimal GstRatePercent { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }

        // What the guest owes: Subtotal - Discount + GST (0 once cancelled)
        public decimal TotalAmount { get; set; }

        // Sum of credit notes issued against this booking's invoice
        public decimal CreditedAmount { get; set; }

        // Sum of debit notes issued against this booking's invoice
        public decimal DebitedAmount { get; set; }

        // Restaurant, damage and other extra charges (incl. GST), billed on their own invoices
        public decimal ChargesAmount { get; set; }

        // What the guest finally owes: room + extra charges, after credit and debit notes
        public decimal NetTotal => TotalAmount + ChargesAmount - CreditedAmount + DebitedAmount;

        // Payments minus refunds. Kept in step with the Payments table by PaymentService.
        public decimal AmountPaid { get; set; }

        // > 0: guest still owes; < 0: hotel owes a refund
        public decimal Balance => NetTotal - AmountPaid;

        public PaymentStatus PaymentStatus =>
            AmountPaid > NetTotal ? PaymentStatus.RefundDue
            : AmountPaid == NetTotal ? PaymentStatus.Paid
            : AmountPaid > 0 ? PaymentStatus.PartiallyPaid
            : PaymentStatus.Unpaid;

        public ICollection<PaymentModel> Payments { get; set; } = new List<PaymentModel>();
    }

    public enum DiscountType
    {
        None,
        Percent,  // DiscountValue = percent of the subtotal
        Amount    // DiscountValue = flat amount off the whole stay
    }

    public enum PaymentStatus
    {
        Unpaid,
        PartiallyPaid,
        Paid,
        RefundDue
    }
}
