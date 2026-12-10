using System.ComponentModel.DataAnnotations;
using HMS.Modules.Master_Objects.Customer_Objects.DTOs;

namespace HMS.Modules.Purchase_Objects.DTOs
{
    // ---------- Suppliers ----------

    public class SupplierRequestDto
    {
        [Required]
        [StringLength(150, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        // Leave empty for unregistered suppliers (their bills carry no ITC)
        [RegularExpression(GstinFormat.Pattern, ErrorMessage = GstinFormat.Message)]
        public string? Gstin { get; set; }

        // 2-digit state code, e.g. "27" (must match the GSTIN's first 2 digits)
        [Required]
        [RegularExpression("^[0-9]{2}$", ErrorMessage = "StateCode must be 2 digits, e.g. 27.")]
        public string StateCode { get; set; } = string.Empty;

        [StringLength(500)] public string? Address { get; set; }
        [StringLength(20)] public string? Phone { get; set; }
        [EmailAddress, StringLength(256)] public string? Email { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class SupplierResponseDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Gstin { get; set; }
        public bool IsRegistered => !string.IsNullOrEmpty(Gstin);
        public string StateCode { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public bool IsActive { get; set; }
    }

    // ---------- Purchase bills ----------

    // POST/PUT api/purchases
    public class PurchaseBillRequestDto
    {
        [Required] public int? SupplierId { get; set; }

        [Required, StringLength(30)]
        public string BillNumber { get; set; } = string.Empty;

        [Required] public DateOnly? BillDate { get; set; }

        // When the supplier was paid (section 16(2): ITC is reversed if unpaid after 180 days)
        public DateOnly? PaidDate { get; set; }

        [StringLength(500)] public string? Notes { get; set; }

        [MinLength(1), MaxLength(50)]
        public List<PurchaseLineRequestDto> Lines { get; set; } = new();
    }

    public class PurchaseLineRequestDto
    {
        [Required, StringLength(200)]
        public string Description { get; set; } = string.Empty;

        [Required, RegularExpression("^[0-9]{4,8}$", ErrorMessage = "HsnSac must be 4 to 8 digits.")]
        public string HsnSac { get; set; } = string.Empty;

        [EnumDataType(typeof(PurchaseCategory))]
        public PurchaseCategory Category { get; set; } = PurchaseCategory.Inputs;

        // TaxableSupplies, NoItcSupplies, Common, Blocked
        [EnumDataType(typeof(ItcUsage))]
        public ItcUsage Usage { get; set; } = ItcUsage.Common;

        [Required, Range(typeof(decimal), "0.01", "100000000")]
        public decimal? TaxableAmount { get; set; }

        [Range(typeof(decimal), "0", "40")]
        public decimal GstRatePercent { get; set; }

        // The total GST printed on the supplier's bill for this line, if it differs by rounding (max Rs 1)
        [Range(typeof(decimal), "0", "100000000")]
        public decimal? TaxAmount { get; set; }
    }

    // PUT api/purchases/{id}/itc  { "claimMonth": "2026-12" }  (null = un-claim)
    public class ClaimItcDto
    {
        [RegularExpression("^[0-9]{4}-(0[1-9]|1[0-2])$", ErrorMessage = "ClaimMonth must look like 2026-12.")]
        public string? ClaimMonth { get; set; }
    }

    // PUT api/purchases/{id}/payment  { "paidDate": "2026-12-15" }
    public class PurchasePaymentDto
    {
        public DateOnly? PaidDate { get; set; }
    }

    // GET api/purchases filters
    public class PurchaseQuery
    {
        public int? SupplierId { get; set; }
        public DateOnly? From { get; set; }          // bill date
        public DateOnly? To { get; set; }
        public bool? Claimed { get; set; }           // false = waiting for GSTR-2B
        public bool? Unpaid { get; set; }
    }

    public class PurchaseBillResponseDto
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string? SupplierGstin { get; set; }
        public string BillNumber { get; set; } = string.Empty;
        public DateOnly BillDate { get; set; }
        public bool IsInterState { get; set; }

        public decimal TaxableAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }

        public string? ItcClaimMonth { get; set; }    // "2026-12", null = not claimed yet
        public DateOnly? PaidDate { get; set; }
        public DateOnly PaymentDeadline { get; set; }  // bill date + 180 days
        public string ItcStatus { get; set; } = string.Empty;
        public string? Notes { get; set; }

        public List<PurchaseLineResponseDto> Lines { get; set; } = new();
    }

    public class PurchaseLineResponseDto
    {
        public string Description { get; set; } = string.Empty;
        public string HsnSac { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Usage { get; set; } = string.Empty;
        public decimal TaxableAmount { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
    }

    public static class PurchaseMappings
    {
        public static SupplierResponseDto ToResponse(this SupplierModel s) => new()
        {
            Id = s.Id, Name = s.Name, Gstin = s.Gstin, StateCode = s.StateCode,
            Address = s.Address, Phone = s.Phone, Email = s.Email, IsActive = s.IsActive
        };

        public static void ApplyTo(this SupplierRequestDto d, SupplierModel s)
        {
            s.Name = d.Name.Trim();
            s.Gstin = string.IsNullOrWhiteSpace(d.Gstin) ? null : d.Gstin.Trim();
            s.StateCode = d.StateCode;
            s.Address = string.IsNullOrWhiteSpace(d.Address) ? null : d.Address.Trim();
            s.Phone = string.IsNullOrWhiteSpace(d.Phone) ? null : d.Phone.Trim();
            s.Email = string.IsNullOrWhiteSpace(d.Email) ? null : d.Email.Trim();
            s.IsActive = d.IsActive;
        }

        public static PurchaseBillResponseDto ToResponse(this PurchaseBillModel b, DateOnly today) => new()
        {
            Id = b.Id,
            SupplierId = b.SupplierId,
            SupplierName = b.Supplier?.Name ?? string.Empty,
            SupplierGstin = b.SupplierGstin,
            BillNumber = b.BillNumber,
            BillDate = b.BillDate,
            IsInterState = b.IsInterState,
            TaxableAmount = b.TaxableAmount,
            IgstAmount = b.IgstAmount,
            CgstAmount = b.CgstAmount,
            SgstAmount = b.SgstAmount,
            TotalAmount = b.TotalAmount,
            ItcClaimMonth = b.ItcClaimMonth?.ToString("yyyy-MM"),
            PaidDate = b.PaidDate,
            PaymentDeadline = b.PaymentDeadline,
            ItcStatus = b.SupplierGstin is null || b.IgstAmount + b.CgstAmount + b.SgstAmount == 0 ? "No ITC (unregistered supplier or no GST)"
                      : b.ItcClaimMonth is null ? "Waiting for GSTR-2B"
                      : b.PaidDate is null && today > b.PaymentDeadline ? $"Claimed {b.ItcClaimMonth:yyyy-MM}; unpaid after 180 days, ITC reversed until paid"
                      : $"Claimed {b.ItcClaimMonth:yyyy-MM}",
            Notes = b.Notes,
            Lines = b.Lines.Select(l => new PurchaseLineResponseDto
            {
                Description = l.Description,
                HsnSac = l.HsnSac,
                Category = l.Category.ToString(),
                Usage = l.Usage.ToString(),
                TaxableAmount = l.TaxableAmount,
                GstRatePercent = l.GstRatePercent,
                IgstAmount = l.IgstAmount,
                CgstAmount = l.CgstAmount,
                SgstAmount = l.SgstAmount
            }).ToList()
        };
    }
}
