using System.ComponentModel.DataAnnotations;

namespace HMS.Modules.Transaction_Objects.DTOs
{
    // POST api/bookings/{id}/charges
    //   { "type": "Restaurant", "description": "Dinner - 2 thali, 1 lassi", "quantity": 1, "unitPrice": 850 }
    //   { "type": "Damage", "description": "Broken bedside lamp", "unitPrice": 1200 }
    // unitPrice is BEFORE GST; GST is added at the type's rate.
    public class PostChargeDto
    {
        [Required]
        [StringLength(30)]
        public string Type { get; set; } = string.Empty;

        [Required]
        [StringLength(300, MinimumLength = 3)]
        public string Description { get; set; } = string.Empty;

        [Range(typeof(decimal), "0.01", "10000")]
        public decimal Quantity { get; set; } = 1;

        [Required]
        [Range(typeof(decimal), "0.01", "10000000")]
        public decimal? UnitPrice { get; set; }

        // Defaults to today; may be any day from check-in to today
        public DateOnly? ChargeDate { get; set; }
    }

    public class ChargeResponseDto
    {
        public int Id { get; set; }
        public int? BookingId { get; set; }
        public int? RestaurantOrderId { get; set; }
        public string Type { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public string SacCode { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public DateOnly ChargeDate { get; set; }
        public int? InvoiceId { get; set; }
        public bool IsInvoiced => InvoiceId.HasValue;
        public string? CreatedBy { get; set; }
    }

    // Result of posting / removing a charge
    public class ChargePostedDto
    {
        public ChargeResponseDto? Charge { get; set; }
        public decimal BookingChargesTotal { get; set; }
        public decimal BookingBalance { get; set; }
        public string PaymentStatusName { get; set; } = string.Empty;
    }

    public class ChargeTypeDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string SacCode { get; set; } = string.Empty;
        public decimal RatePercent { get; set; }
        public string InvoicePrefix { get; set; } = string.Empty;
    }

    public static class ChargeMappings
    {
        public static ChargeResponseDto ToResponse(this ChargeModel c) => new()
        {
            Id = c.Id,
            BookingId = c.BookingId,
            RestaurantOrderId = c.RestaurantOrderId,
            Type = c.TypeCode,
            TypeName = c.TypeName,
            SacCode = c.SacCode,
            Description = c.Description,
            Quantity = c.Quantity,
            UnitPrice = c.UnitPrice,
            TaxableAmount = c.TaxableAmount,
            GstRatePercent = c.GstRatePercent,
            CgstAmount = c.CgstAmount,
            SgstAmount = c.SgstAmount,
            TotalAmount = c.TotalAmount,
            ChargeDate = c.ChargeDate,
            InvoiceId = c.InvoiceId,
            CreatedBy = c.CreatedBy?.UserName
        };
    }
}
