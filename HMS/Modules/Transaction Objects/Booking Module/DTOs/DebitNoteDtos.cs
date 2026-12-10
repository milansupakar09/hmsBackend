using System.ComponentModel.DataAnnotations;
using HMS.Services;

namespace HMS.Modules.Transaction_Objects.DTOs
{
    // POST api/invoices/{id}/debit-notes
    //   { "taxableAmount": 1000, "reason": "Minibar consumed, found after check-out",
    //     "payment": { "method": 0 } }
    // taxableAmount is BEFORE GST; GST is added at the invoice's rate.
    // Leave "payment" out to bill now and collect later via /payments.
    public class IssueDebitNoteDto
    {
        [Required]
        [Range(typeof(decimal), "0.01", "10000000")]
        public decimal? TaxableAmount { get; set; }

        [Required]
        [StringLength(300, MinimumLength = 5)]
        public string Reason { get; set; } = string.Empty;

        public DebitNotePaymentDto? Payment { get; set; }
    }

    public class DebitNotePaymentDto
    {
        [Required]
        [EnumDataType(typeof(PaymentMethod))]
        public PaymentMethod? Method { get; set; }

        [StringLength(100)]
        public string? Reference { get; set; }
    }

    public class DebitNoteResponseDto
    {
        public int Id { get; set; }
        public string DebitNoteNumber { get; set; } = string.Empty;
        public DateOnly DebitNoteDate { get; set; }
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

    // Result of issuing a debit note
    public class DebitNoteIssuedDto
    {
        public DebitNoteResponseDto DebitNote { get; set; } = null!;
        public decimal PaidAmount { get; set; }              // collected in the same step (0 if not)
        public decimal InvoiceTotal { get; set; }
        public decimal TotalDebited { get; set; }            // all debit notes on this invoice
        public decimal TotalCredited { get; set; }
        public decimal BookingBalance { get; set; }          // > 0 = guest still owes
        public string PaymentStatusName { get; set; } = string.Empty;
    }

    // Short form shown on invoices
    public class DebitNoteSummaryDto
    {
        public int Id { get; set; }
        public string DebitNoteNumber { get; set; } = string.Empty;
        public DateOnly DebitNoteDate { get; set; }
        public decimal TotalAmount { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public static class DebitNoteMappings
    {
        // Load with .Include(d => d.Invoice).Include(d => d.CreatedBy)
        public static DebitNoteResponseDto ToResponse(this DebitNoteModel d) => new()
        {
            Id = d.Id,
            DebitNoteNumber = d.DebitNoteNumber,
            DebitNoteDate = d.DebitNoteDate,
            FinancialYear = d.FinancialYear,
            Reason = d.Reason,
            InvoiceId = d.InvoiceId,
            InvoiceNumber = d.Invoice.InvoiceNumber,
            InvoiceDate = d.Invoice.InvoiceDate,
            BookingId = d.BookingId,
            HotelName = d.Invoice.HotelName,
            HotelAddress = d.Invoice.HotelAddress,
            HotelGstin = d.Invoice.HotelGstin,
            HotelState = $"{d.Invoice.HotelStateName} ({d.Invoice.HotelStateCode})",
            CustomerId = d.Invoice.CustomerId,
            BillToName = d.Invoice.BillToName,
            BillToAddress = d.Invoice.BillToAddress,
            BillToGstin = d.Invoice.BillToGstin,
            IsB2B = d.Invoice.IsB2B,
            PlaceOfSupply = d.Invoice.PlaceOfSupply,
            SacCode = d.Invoice.SacCode,
            TaxableAmount = d.TaxableAmount,
            GstRatePercent = d.GstRatePercent,
            CgstAmount = d.CgstAmount,
            SgstAmount = d.SgstAmount,
            TotalAmount = d.TotalAmount,
            CreatedBy = d.CreatedBy?.UserName
        };

        public static DebitNoteSummaryDto ToSummary(this DebitNoteModel d) => new()
        {
            Id = d.Id,
            DebitNoteNumber = d.DebitNoteNumber,
            DebitNoteDate = d.DebitNoteDate,
            TotalAmount = d.TotalAmount,
            Reason = d.Reason
        };
    }
}
