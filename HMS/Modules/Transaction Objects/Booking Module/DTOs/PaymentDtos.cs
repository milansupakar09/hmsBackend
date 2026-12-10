using System.ComponentModel.DataAnnotations;

namespace HMS.Modules.Transaction_Objects.DTOs
{
    // Body for POST api/bookings/{id}/payments and /refunds
    public class RecordPaymentDto
    {
        [Required]
        [Range(typeof(decimal), "0.01", "10000000")]
        public decimal? Amount { get; set; }

        [Required]
        [EnumDataType(typeof(PaymentMethod))]
        public PaymentMethod? Method { get; set; }

        // Card slip / UPI transaction id / bank reference
        [StringLength(100)]
        public string? Reference { get; set; }

        [StringLength(500)]
        public string? Notes { get; set; }
    }

    // GET api/payments filters. Dates are the hotel's local days, inclusive.
    public class PaymentQuery
    {
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public PaymentMethod? Method { get; set; }
        public PaymentType? Type { get; set; }
    }

    public class PaymentResponseDto
    {
        public int Id { get; set; }
        public int BookingId { get; set; }
        public PaymentType Type { get; set; }
        public string TypeName => Type.ToString();
        public decimal Amount { get; set; }
        public PaymentMethod Method { get; set; }
        public string MethodName => Method.ToString();
        public string? Reference { get; set; }
        public string? Notes { get; set; }
        public DateTime PaidOn { get; set; }
        public string? RecordedBy { get; set; }
    }

    // A booking's bill: what's owed, what's paid, and every payment/refund
    public class BookingBillDto
    {
        public int BookingId { get; set; }
        public BookingStatus Status { get; set; }
        public string StatusName => Status.ToString();
        public string? HotelGstin { get; set; }
        public decimal RatePerNight { get; set; }
        public int Nights { get; set; }
        public decimal Subtotal { get; set; }
        public string? DiscountReason { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal CreditedAmount { get; set; }
        public decimal DebitedAmount { get; set; }
        public decimal ChargesAmount { get; set; }
        public decimal NetTotal { get; set; }
        public decimal AmountPaid { get; set; }
        public decimal Balance { get; set; }
        public PaymentStatus PaymentStatus { get; set; }
        public string PaymentStatusName => PaymentStatus.ToString();
        public List<PaymentResponseDto> Payments { get; set; } = new();
    }

    // GET api/payments: list plus totals (e.g. the day's collection)
    public class PaymentReportDto
    {
        public decimal TotalReceived { get; set; }
        public decimal TotalRefunded { get; set; }
        public decimal Net => TotalReceived - TotalRefunded;
        public Dictionary<string, decimal> NetByMethod { get; set; } = new();
        public List<PaymentResponseDto> Payments { get; set; } = new();
    }

    public static class PaymentMappings
    {
        public static PaymentResponseDto ToResponse(this PaymentModel p) => new()
        {
            Id = p.Id,
            BookingId = p.BookingId,
            Type = p.Type,
            Amount = p.Amount,
            Method = p.Method,
            Reference = p.Reference,
            Notes = p.Notes,
            PaidOn = p.PaidOn,
            RecordedBy = p.RecordedBy?.UserName
        };

        public static BookingBillDto ToBill(this BookingModel b, IEnumerable<PaymentModel> payments, string? gstin) => new()
        {
            BookingId = b.Id,
            Status = b.Status,
            HotelGstin = string.IsNullOrWhiteSpace(gstin) ? null : gstin,
            RatePerNight = b.RatePerNight,
            Nights = b.Nights,
            Subtotal = b.Status == BookingStatus.Cancelled ? 0 : b.Subtotal,
            DiscountReason = b.DiscountReason,
            DiscountAmount = b.DiscountAmount,
            TaxableAmount = b.TaxableAmount,
            GstRatePercent = b.GstRatePercent,
            CgstAmount = b.CgstAmount,
            SgstAmount = b.SgstAmount,
            TotalAmount = b.TotalAmount,
            CreditedAmount = b.CreditedAmount,
            DebitedAmount = b.DebitedAmount,
            ChargesAmount = b.ChargesAmount,
            NetTotal = b.NetTotal,
            AmountPaid = b.AmountPaid,
            Balance = b.Balance,
            PaymentStatus = b.PaymentStatus,
            Payments = payments.OrderBy(p => p.PaidOn).Select(p => p.ToResponse()).ToList()
        };
    }
}
