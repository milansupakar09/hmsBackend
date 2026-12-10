using HMS.Services;

namespace HMS.Modules.Transaction_Objects.DTOs
{
    public class InvoiceResponseDto
    {
        public int Id { get; set; }
        public InvoiceKind Kind { get; set; }
        public string KindName => Kind.ToString();     // "Room" or "Charges"
        public string? ChargeType { get; set; }        // "Restaurant", "Damage" (Charges invoices)
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateOnly InvoiceDate { get; set; }
        public string FinancialYear { get; set; } = string.Empty;
        public int? BookingId { get; set; }

        public string HotelName { get; set; } = string.Empty;
        public string? HotelAddress { get; set; }
        public string HotelGstin { get; set; } = string.Empty;
        public string HotelState { get; set; } = string.Empty;

        public int? CustomerId { get; set; }
        public string BillToName { get; set; } = string.Empty;
        public string? BillToAddress { get; set; }
        public string? BillToPhone { get; set; }
        public string? BillToGstin { get; set; }
        public bool IsB2B { get; set; }
        public string PlaceOfSupply { get; set; } = string.Empty;
        public bool ReverseCharge => false;

        public string Description { get; set; } = string.Empty;
        public string SacCode { get; set; } = string.Empty;
        public int Nights { get; set; }
        public decimal RatePerNight { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public string? DiscountReason { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal CgstRatePercent => GstRatePercent / 2;
        public decimal SgstRatePercent => GstRatePercent / 2;
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string TotalInWords => AmountInWords.Rupees(TotalAmount);
        public decimal AmountPaid { get; set; }                 // at the time of issue
        public decimal Balance => TotalAmount - AmountPaid;

        // Charges invoices: the itemised charges billed
        public List<ChargeResponseDto> Lines { get; set; } = new();

        // Credit notes issued against this invoice since (the invoice itself never changes)
        public List<CreditNoteSummaryDto> CreditNotes { get; set; } = new();
        public List<DebitNoteSummaryDto> DebitNotes { get; set; } = new();
        public decimal CreditedAmount => CreditNotes.Sum(c => c.TotalAmount);
        public decimal DebitedAmount => DebitNotes.Sum(d => d.TotalAmount);
        public decimal NetAmount => TotalAmount - CreditedAmount + DebitedAmount;
    }

    // GET api/invoices filters (invoice dates, inclusive)
    public class InvoiceQuery
    {
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public bool? B2B { get; set; }
    }

    // GET api/invoices: list + GST totals for the period (handy when filing GSTR-1 / GSTR-3B)
    public class InvoiceReportDto
    {
        public int Count { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        // Credit notes DATED in the period (they reduce this period's GST, whatever the invoice date)
        public CreditNoteTotalsDto CreditNotes { get; set; } = new();
        public DebitNoteTotalsDto DebitNotes { get; set; } = new();

        // Invoices - credit notes + debit notes
        public decimal NetTaxableAmount => TaxableAmount - CreditNotes.TaxableAmount + DebitNotes.TaxableAmount;
        public decimal NetCgstAmount => CgstAmount - CreditNotes.CgstAmount + DebitNotes.CgstAmount;
        public decimal NetSgstAmount => SgstAmount - CreditNotes.SgstAmount + DebitNotes.SgstAmount;

        public InvoiceTotalsDto B2B { get; set; } = new();
        public InvoiceTotalsDto B2C { get; set; } = new();
        public List<InvoiceTotalsByRateDto> ByRate { get; set; } = new();
        public List<InvoiceResponseDto> Invoices { get; set; } = new();
    }

    public class InvoiceTotalsDto
    {
        public int Count { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal GstAmount { get; set; }
    }

    public class CreditNoteTotalsDto
    {
        public int Count { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public List<CreditNoteResponseDto> Notes { get; set; } = new();
    }

    public class DebitNoteTotalsDto
    {
        public int Count { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public List<DebitNoteResponseDto> Notes { get; set; } = new();
    }

    public class InvoiceTotalsByRateDto
    {
        public decimal GstRatePercent { get; set; }
        public string SacCode { get; set; } = string.Empty;
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
    }

    public static class InvoiceMappings
    {
        public static InvoiceResponseDto ToResponse(this InvoiceModel i) => new()
        {
            Id = i.Id,
            Kind = i.Kind,
            ChargeType = i.ChargeTypeCode,
            InvoiceNumber = i.InvoiceNumber,
            InvoiceDate = i.InvoiceDate,
            FinancialYear = i.FinancialYear,
            BookingId = i.BookingId,
            HotelName = i.HotelName,
            HotelAddress = i.HotelAddress,
            HotelGstin = i.HotelGstin,
            HotelState = $"{i.HotelStateName} ({i.HotelStateCode})",
            CustomerId = i.CustomerId,
            BillToName = i.BillToName,
            BillToAddress = i.BillToAddress,
            BillToPhone = i.BillToPhone,
            BillToGstin = i.BillToGstin,
            IsB2B = i.IsB2B,
            PlaceOfSupply = i.PlaceOfSupply,
            Description = i.Description,
            SacCode = i.SacCode,
            Nights = i.Nights,
            RatePerNight = i.RatePerNight,
            Subtotal = i.Subtotal,
            DiscountAmount = i.DiscountAmount,
            DiscountReason = i.DiscountReason,
            TaxableAmount = i.TaxableAmount,
            GstRatePercent = i.GstRatePercent,
            CgstAmount = i.CgstAmount,
            SgstAmount = i.SgstAmount,
            TotalAmount = i.TotalAmount,
            AmountPaid = i.AmountPaid
        };
    }
}
