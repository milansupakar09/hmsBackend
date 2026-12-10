using System.ComponentModel.DataAnnotations;
using HMS.Models.AccomodationModule;

namespace HMS.Modules.Transaction_Objects.DTOs
{
    // Fields shared by every booking request. Dates are "yyyy-MM-dd".
    public class BookingRequestBase
    {
        [Required]
        public int? RoomId { get; set; }

        [Required]
        public DateOnly? CheckIn { get; set; }

        [Required]
        public DateOnly? CheckOut { get; set; }

        [Range(1, 1000)]
        public int Guests { get; set; } = 1;

        [StringLength(500)]
        public string? Notes { get; set; }
    }

    // POST api/bookings (staff books for a customer)
    public class CreateBookingDto : BookingRequestBase
    {
        [Required]
        public int? CustomerId { get; set; }
    }

    // POST api/bookings/my (customer books for themselves) and PUT api/bookings/{id}
    public class BookingDto : BookingRequestBase { }

    // GET api/bookings filters (all optional). From/To return bookings overlapping that range.
    public class BookingQuery
    {
        public int? CustomerId { get; set; }
        public int? RoomId { get; set; }
        public BookingStatus? Status { get; set; }
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
    }

    public class BookingResponseDto
    {
        public int Id { get; set; }

        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;

        public int RoomId { get; set; }
        public string RoomNumber { get; set; } = string.Empty;
        public RoomCategory RoomCategory { get; set; }

        public DateOnly CheckIn { get; set; }
        public DateOnly CheckOut { get; set; }
        public int Nights { get; set; }
        public int Guests { get; set; }

        public BookingStatus Status { get; set; }
        public string StatusName => Status.ToString();
        public string? Notes { get; set; }

        // Price breakdown: Subtotal - Discount = Taxable; + CGST + SGST = Total
        public decimal RatePerNight { get; set; }
        public decimal Subtotal { get; set; }
        public DiscountType DiscountType { get; set; }
        public string DiscountTypeName => DiscountType.ToString();
        public decimal DiscountValue { get; set; }
        public string? DiscountReason { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal GstAmount => CgstAmount + SgstAmount;
        public decimal TotalAmount { get; set; }
        public decimal CreditedAmount { get; set; }   // credit notes issued after the invoice
        public decimal DebitedAmount { get; set; }    // debit notes issued after the invoice
        public decimal ChargesAmount { get; set; }    // restaurant, damage, ... (incl. GST), on their own invoices
        public decimal NetTotal { get; set; }         // TotalAmount + ChargesAmount - CreditedAmount + DebitedAmount

        public decimal AmountPaid { get; set; }
        public decimal Balance { get; set; }          // > 0 owed by guest, < 0 refund due
        public PaymentStatus PaymentStatus { get; set; }
        public string PaymentStatusName => PaymentStatus.ToString();

        public DateTime CreatedOn { get; set; }
        public DateTime? CheckedInAt { get; set; }
        public DateTime? CheckedOutAt { get; set; }
        public DateTime? CancelledAt { get; set; }
    }

    // GET api/bookings/availability result
    public class AvailableRoomDto
    {
        public int RoomId { get; set; }
        public string RoomNumber { get; set; } = string.Empty;
        public RoomCategory Category { get; set; }
        public int? GuestCapacity { get; set; }
        public VentilationType? VentilationType { get; set; }
        public bool IsReady { get; set; }
        public decimal PricePerNight { get; set; }
        public int Nights { get; set; }
        public decimal Subtotal { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal GstAmount { get; set; }
        public decimal TotalForStay { get; set; }   // incl. GST
    }

    // PUT api/bookings/{id}/discount
    //   { "type": 1, "value": 10, "reason": "Corporate rate" }   -> 10% off
    //   { "type": 2, "value": 500, "reason": "Late check-in" }    -> 500 off the stay
    //   { "type": 0 }                                             -> remove discount
    public class SetDiscountDto
    {
        [Required]
        [EnumDataType(typeof(DiscountType))]
        public DiscountType? Type { get; set; }

        [Range(typeof(decimal), "0", "10000000")]
        public decimal? Value { get; set; }

        [StringLength(200)]
        public string? Reason { get; set; }
    }

    public static class BookingMappings
    {
        // Load with .Include(b => b.Customer).Include(b => b.Room)
        public static BookingResponseDto ToResponse(this BookingModel b) => new()
        {
            Id = b.Id,
            CustomerId = b.CustomerId,
            CustomerName = b.Customer?.Name ?? string.Empty,
            CustomerPhone = b.Customer?.PhoneNumber ?? string.Empty,
            RoomId = b.RoomId,
            RoomNumber = b.Room?.RoomNumber ?? string.Empty,
            RoomCategory = b.Room?.Category ?? default,
            CheckIn = b.CheckIn,
            CheckOut = b.CheckOut,
            Nights = b.Nights,
            Guests = b.Guests,
            Status = b.Status,
            Notes = b.Notes,
            RatePerNight = b.RatePerNight,
            Subtotal = b.Status == BookingStatus.Cancelled ? 0 : b.Subtotal,
            DiscountType = b.DiscountType,
            DiscountValue = b.DiscountValue,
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
            CreatedOn = b.CreatedOn,
            CheckedInAt = b.CheckedInAt,
            CheckedOutAt = b.CheckedOutAt,
            CancelledAt = b.CancelledAt
        };
    }
}
