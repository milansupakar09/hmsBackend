using HMS.Models.BaseObjects;
using HMS.Modules.Security_Objects;

namespace HMS.Modules.Transaction_Objects
{
    public enum PaymentMethod
    {
        Cash,
        Card,
        Upi,
        BankTransfer,
        Online
    }

    public enum PaymentType
    {
        Payment, // money in from the guest
        Refund   // money back to the guest
    }

    // One money movement for a booking. Rows are never edited or deleted (audit trail);
    // a mistake is corrected with a refund.
    public class PaymentModel : BaseObject
    {
        public int BookingId { get; set; }
        public BookingModel Booking { get; set; } = null!;

        public PaymentType Type { get; set; } = PaymentType.Payment;

        // Always positive; Type says which direction
        public decimal Amount { get; set; }

        public PaymentMethod Method { get; set; }

        // Card slip / UPI transaction id / bank reference
        public string? Reference { get; set; }

        public string? Notes { get; set; }

        public DateTime PaidOn { get; set; } = DateTime.UtcNow;

        // Staff member who recorded it
        public int? RecordedByUserId { get; set; }
        public ApplicationUser? RecordedBy { get; set; }
    }
}
