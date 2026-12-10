namespace HMS.Modules.Transaction_Objects.DTOs
{
    // GET api/gst/returns?month=2026-12   (or ?from=2026-10-01&to=2026-12-31 for a quarter)
    public class GstReturnQuery
    {
        public string? Month { get; set; }   // "yyyy-MM"
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
    }

    // Everything needed to file GSTR-1 and the outward-supply part of GSTR-3B for a period.
    // Hotel stays are always intra-state (place of supply = hotel's state), so IGST is always 0.
    public class GstReturnSummaryDto
    {
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public string? Gstin { get; set; }
        public string? LegalName { get; set; }

        public Gstr1Dto Gstr1 { get; set; } = new();
        public Gstr3bDto Gstr3b { get; set; } = new();
        public GstReturnCheckDto Check { get; set; } = new();
    }

    public class Gstr1Dto
    {
        public List<GstB2bRow> B2b { get; set; } = new();          // Table 4A: invoices to registered recipients
        public List<GstB2csRow> B2cs { get; set; } = new();        // Table 7: B2C, by place of supply + rate (net of B2C notes)
        public List<GstCdnrRow> Cdnr { get; set; } = new();        // Table 9B: credit/debit notes to registered recipients
        public List<GstHsnRow> HsnB2b { get; set; } = new();       // Table 12 (B2B tab)
        public List<GstHsnRow> HsnB2c { get; set; } = new();       // Table 12 (B2C tab)
        public List<GstDocumentRow> Documents { get; set; } = new(); // Table 13: series issued
    }

    public class GstB2bRow
    {
        public string RecipientGstin { get; set; } = string.Empty;
        public string ReceiverName { get; set; } = string.Empty;
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateOnly InvoiceDate { get; set; }
        public decimal InvoiceValue { get; set; }
        public string PlaceOfSupply { get; set; } = string.Empty;  // "27-Maharashtra"
        public string ReverseCharge => "N";
        public string InvoiceType => "Regular B2B";
        public decimal Rate { get; set; }
        public decimal TaxableValue { get; set; }
        public decimal Cgst { get; set; }
        public decimal Sgst { get; set; }
        public decimal Igst => 0;
        public decimal Cess => 0;
    }

    public class GstB2csRow
    {
        public string Type => "OE";
        public string PlaceOfSupply { get; set; } = string.Empty;
        public decimal Rate { get; set; }
        public decimal TaxableValue { get; set; }
        public decimal Cgst { get; set; }
        public decimal Sgst { get; set; }
        public decimal Cess => 0;
    }

    public class GstCdnrRow
    {
        public string RecipientGstin { get; set; } = string.Empty;
        public string ReceiverName { get; set; } = string.Empty;
        public string NoteNumber { get; set; } = string.Empty;
        public DateOnly NoteDate { get; set; }
        public string NoteType { get; set; } = string.Empty;       // "C" credit, "D" debit
        public string OriginalInvoiceNumber { get; set; } = string.Empty;
        public DateOnly OriginalInvoiceDate { get; set; }
        public string PlaceOfSupply { get; set; } = string.Empty;
        public string ReverseCharge => "N";
        public string NoteSupplyType => "Regular B2B";
        public decimal NoteValue { get; set; }
        public decimal Rate { get; set; }
        public decimal TaxableValue { get; set; }
        public decimal Cgst { get; set; }
        public decimal Sgst { get; set; }
        public decimal Cess => 0;
    }

    public class GstHsnRow
    {
        public string Hsn { get; set; } = string.Empty;            // SAC code for services
        public string Description { get; set; } = string.Empty;
        public string Uqc => "NA";                                 // services: no unit quantity code
        public decimal TotalQuantity => 0;
        public decimal Rate { get; set; }
        public decimal TotalValue { get; set; }                    // taxable + tax
        public decimal TaxableValue { get; set; }
        public decimal Igst => 0;
        public decimal Cgst { get; set; }
        public decimal Sgst { get; set; }
        public decimal Cess => 0;
    }

    public class GstDocumentRow
    {
        public string NatureOfDocument { get; set; } = string.Empty;   // "Invoices for outward supply", "Credit Note", "Debit Note"
        public string Series { get; set; } = string.Empty;
        public string FromNumber { get; set; } = string.Empty;
        public string ToNumber { get; set; } = string.Empty;
        public int TotalNumber { get; set; }
        public int Cancelled => 0;                                     // documents are never cancelled here
        public int NetIssued => TotalNumber - Cancelled;
    }

    public class Gstr3bDto
    {
        // 3.1(a) Outward taxable supplies (other than zero rated, nil rated and exempted):
        // invoices - credit notes + debit notes dated in the period
        public GstTaxTotals OutwardTaxableSupplies { get; set; } = new();

        // Table 4: input tax credit from purchase bills claimed in the period
        public ItcTableDto Itc { get; set; } = new();

        // Table 6.1: tax payable after using the credit (Rule 88A order)
        public TaxPaymentDto TaxPayable { get; set; } = new();

        public string Note => "Opening balance of the electronic credit ledger (credit carried from earlier months) isn't tracked; " +
                              "add it in the portal. Rule 42 reversal here is the monthly provisional figure; the annual true-up is done by your accountant.";
    }

    public class GstTaxTotals
    {
        public decimal TaxableValue { get; set; }
        public decimal Igst => 0;
        public decimal Cgst { get; set; }
        public decimal Sgst { get; set; }
        public decimal Cess => 0;
        public decimal TotalTax => Cgst + Sgst;
    }

    public class TaxHeads
    {
        public decimal Igst { get; set; }
        public decimal Cgst { get; set; }
        public decimal Sgst { get; set; }
        public decimal Total => Igst + Cgst + Sgst;

        public static TaxHeads operator +(TaxHeads a, TaxHeads b) => new() { Igst = a.Igst + b.Igst, Cgst = a.Cgst + b.Cgst, Sgst = a.Sgst + b.Sgst };
        public static TaxHeads operator -(TaxHeads a, TaxHeads b) => new() { Igst = a.Igst - b.Igst, Cgst = a.Cgst - b.Cgst, Sgst = a.Sgst - b.Sgst };
    }

    public class ItcTableDto
    {
        public TaxHeads AllOtherItc4A5 { get; set; } = new();            // gross ITC on bills claimed this period (+ reclaimed)
        public ItcReversalDto Reversed4B1 { get; set; } = new();         // rules 38/42/43 and section 17(5)
        public TaxHeads Reversed4B2 { get; set; } = new();               // others: unpaid to supplier after 180 days
        public TaxHeads NetItc4C { get; set; } = new();                  // 4A - 4B
        public TaxHeads Reclaimed4D1 { get; set; } = new();              // paid after 180 days: reversal taken back (included in 4A)

        // Rule 42: share of common ITC reversed = turnover WITHOUT ITC / total turnover of the period
        public decimal TurnoverWithoutItc { get; set; }
        public decimal TotalTurnover { get; set; }
        public decimal Rule42Ratio { get; set; }

        public int BillsClaimed { get; set; }
        public List<PendingItcDto> PendingGstr2b { get; set; } = new();  // registered bills not claimed yet
        public List<string> Notes { get; set; } = new();
    }

    public class ItcReversalDto
    {
        public TaxHeads Blocked17_5 { get; set; } = new();
        public TaxHeads UsedForNoItcSupplies { get; set; } = new();
        public TaxHeads Rule42CommonShare { get; set; } = new();
        public TaxHeads Total => Blocked17_5 + UsedForNoItcSupplies + Rule42CommonShare;
    }

    public class PendingItcDto
    {
        public int PurchaseBillId { get; set; }
        public string Supplier { get; set; } = string.Empty;
        public string BillNumber { get; set; } = string.Empty;
        public DateOnly BillDate { get; set; }
        public decimal Tax { get; set; }
        public string LastMonthToClaim { get; set; } = string.Empty;
        public bool Lapsed { get; set; }   // section 16(4) time limit passed: this ITC can no longer be claimed
    }

    public class TaxPaymentDto
    {
        public TaxHeads Liability { get; set; } = new();
        public decimal IgstCreditUsedForIgst { get; set; }
        public decimal IgstCreditUsedForCgst { get; set; }
        public decimal IgstCreditUsedForSgst { get; set; }
        public decimal CgstCreditUsedForCgst { get; set; }
        public decimal SgstCreditUsedForSgst { get; set; }
        public TaxHeads PayableInCash { get; set; } = new();
        public TaxHeads CreditCarriedForward { get; set; } = new();
    }

    // B2B + B2CS + CDNR (credit negative, debit positive) must equal GSTR-3B 3.1(a)
    public class GstReturnCheckDto
    {
        public bool Reconciles { get; set; }
        public GstTaxTotals FromGstr1Sections { get; set; } = new();
        public GstTaxTotals FromGstr3b { get; set; } = new();
        public int Invoices { get; set; }
        public int CreditNotes { get; set; }
        public int DebitNotes { get; set; }
        public List<string> Warnings { get; set; } = new();
    }
}
