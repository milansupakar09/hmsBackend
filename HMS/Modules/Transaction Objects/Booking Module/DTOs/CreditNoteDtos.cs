using System.ComponentModel.DataAnnotations;
using HMS.Services;

namespace HMS.Modules.Transaction_Objects.DTOs
{
    // POST api/invoices/{id}/credit-notes
    //   { "amount": 1050, "reason": "AC not working on night 1", "refund": { "method": 2, "reference": "UPI-991" } }
    // amount includes GST; it's split back into taxable value + CGST + SGST at the invoice's rate.
    // Leave "refund" out to credit now and pay the money back later via /refunds.
    public class IssueCreditNoteDto
    {
        [Required]
        [Range(typeof(decimal), "0.01", "10000000")]
        public decimal? Amount { get; set; }

        [Required]
        [StringLength(300, MinimumLength = 5)]
        public string Reason { get; set; } = string.Empty;

        public CreditNoteRefundDto? Refund { get; set; }
    }

    public class CreditNoteRefundDto
    {
        [Required]
        [EnumDataType(typeof(PaymentMethod))]
        public PaymentMethod? Method { get; set; }

        [StringLength(100)]
        public string? Reference { get; set; }
    }

    public class CreditNoteResponseDto
    {
        public int Id { get; set; }
        public string CreditNoteNumber { get; set; } = string.Empty;
        public DateOnly CreditNoteDate { get; set; }
        public string FinancialYear { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;

        // Original invoice
        public int InvoiceId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateOnly InvoiceDate { get; set; }
        public int BookingId { get; set; }

        // Parties (copied from the invoice)
        public string HotelName { get; set; } = string.Empty;
        public string? HotelAddress { get; set; }
        public string HotelGstin { get; set; } = string.Empty;
        public string HotelState { get; set; } = string.Empty;
        public int? CustomerId { get; set; }
        public string BillToName { get; set; } = string.Empty;
        public string? BillToAddress { get; set; }
        public string? BillToGstin { get; set; }
        public bool IsB2B { get; set; }
        public string PlaceOfSupply { get; set; } = string.Empty;
        public string SacCode { get; set; } = string.Empty;

        public decimal TaxableAmount { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal CgstRatePercent => GstRatePercent / 2;
        public decimal SgstRatePercent => GstRatePercent / 2;
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string TotalInWords => AmountInWords.Rupees(TotalAmount);

        public string? CreatedBy { get; set; }
    }

    // Result of issuing a credit note
    public class CreditNoteIssuedDto
    {
        public CreditNoteResponseDto CreditNote { get; set; } = null!;
        public decimal RefundedAmount { get; set; }          // refunded in the same step (0 if not)
        public decimal InvoiceTotal { get; set; }
        public decimal TotalCredited { get; set; }           // all credit notes on this invoice
        public decimal BookingBalance { get; set; }          // < 0 = refund still due to guest
        public string PaymentStatusName { get; set; } = string.Empty;
    }

    // Short form shown on invoices
    public class CreditNoteSummaryDto
    {
        public int Id { get; set; }
        public string CreditNoteNumber { get; set; } = string.Empty;
        public DateOnly CreditNoteDate { get; set; }
        public decimal TotalAmount { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public static class CreditNoteMappings
    {
        // Load with .Include(c => c.Invoice).Include(c => c.CreatedBy)
        public static CreditNoteResponseDto ToResponse(this CreditNoteModel c) => new()
        {
            Id = c.Id,
            CreditNoteNumber = c.CreditNoteNumber,
            CreditNoteDate = c.CreditNoteDate,
            FinancialYear = c.FinancialYear,
            Reason = c.Reason,
            InvoiceId = c.InvoiceId,
            InvoiceNumber = c.Invoice.InvoiceNumber,
            InvoiceDate = c.Invoice.InvoiceDate,
            BookingId = c.BookingId,
            HotelName = c.Invoice.HotelName,
            HotelAddress = c.Invoice.HotelAddress,
            HotelGstin = c.Invoice.HotelGstin,
            HotelState = $"{c.Invoice.HotelStateName} ({c.Invoice.HotelStateCode})",
            CustomerId = c.Invoice.CustomerId,
            BillToName = c.Invoice.BillToName,
            BillToAddress = c.Invoice.BillToAddress,
            BillToGstin = c.Invoice.BillToGstin,
            IsB2B = c.Invoice.IsB2B,
            PlaceOfSupply = c.Invoice.PlaceOfSupply,
            SacCode = c.Invoice.SacCode,
            TaxableAmount = c.TaxableAmount,
            GstRatePercent = c.GstRatePercent,
            CgstAmount = c.CgstAmount,
            SgstAmount = c.SgstAmount,
            TotalAmount = c.TotalAmount,
            CreatedBy = c.CreatedBy?.UserName
        };

        public static CreditNoteSummaryDto ToSummary(this CreditNoteModel c) => new()
        {
            Id = c.Id,
            CreditNoteNumber = c.CreditNoteNumber,
            CreditNoteDate = c.CreditNoteDate,
            TotalAmount = c.TotalAmount,
            Reason = c.Reason
        };
    }
}
