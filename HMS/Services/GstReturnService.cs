using System.Globalization;
using System.Text;
using HMS.Modules.Transaction_Objects;
using HMS.Modules.Transaction_Objects.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HMS.Services
{
    // Builds the GSTR-1 tables and GSTR-3B 3.1(a) for a period from issued invoices, credit notes and debit notes.
    // Documents are counted in the period they're DATED (a credit note in December against a November invoice
    // is reported in December's return).
    public class GstReturnService : IGstReturnService
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private readonly IDbContextService _db;
        private readonly InvoiceSettings _hotel;
        private readonly GstSettings _gst;
        private readonly ChargeSettings _charges;
        private readonly TimeProvider _time;

        public GstReturnService(IDbContextService db, IOptions<InvoiceSettings> hotel, IOptions<GstSettings> gst,
                                IOptions<ChargeSettings> charges, TimeProvider time)
        {
            _db = db;
            _hotel = hotel.Value;
            _gst = gst.Value;
            _charges = charges.Value;
            _time = time;
        }

        public async Task<GstReturnSummaryDto> GetSummaryAsync(GstReturnQuery query, CancellationToken ct = default)
        {
            var (from, to) = Period(query);

            var invoices = await _db.Invoices.AsNoTracking()
                .Where(i => i.InvoiceDate >= from && i.InvoiceDate <= to)
                .OrderBy(i => i.Series).ThenBy(i => i.Sequence).ToListAsync(ct);
            var credits = await _db.CreditNotes.AsNoTracking().Include(c => c.Invoice)
                .Where(c => c.CreditNoteDate >= from && c.CreditNoteDate <= to)
                .OrderBy(c => c.Sequence).ToListAsync(ct);
            var debits = await _db.DebitNotes.AsNoTracking().Include(d => d.Invoice)
                .Where(d => d.DebitNoteDate >= from && d.DebitNoteDate <= to)
                .OrderBy(d => d.Sequence).ToListAsync(ct);

            // Every document as signed amounts: invoices and debit notes +, credit notes -
            var lines = invoices.Select(i => new Line(i.IsB2B, Pos(i), i.SacCode, i.GstRatePercent, i.TaxableAmount, i.CgstAmount, i.SgstAmount))
                .Concat(credits.Select(c => new Line(c.Invoice.IsB2B, Pos(c.Invoice), c.Invoice.SacCode, c.GstRatePercent, -c.TaxableAmount, -c.CgstAmount, -c.SgstAmount)))
                .Concat(debits.Select(d => new Line(d.Invoice.IsB2B, Pos(d.Invoice), d.Invoice.SacCode, d.GstRatePercent, d.TaxableAmount, d.CgstAmount, d.SgstAmount)))
                .ToList();

            var gstr1 = new Gstr1Dto
            {
                B2b = invoices.Where(i => i.IsB2B).Select(i => new GstB2bRow
                {
                    RecipientGstin = i.BillToGstin!,
                    ReceiverName = i.BillToName,
                    InvoiceNumber = i.InvoiceNumber,
                    InvoiceDate = i.InvoiceDate,
                    InvoiceValue = i.TotalAmount,
                    PlaceOfSupply = Pos(i),
                    Rate = i.GstRatePercent,
                    TaxableValue = i.TaxableAmount,
                    Cgst = i.CgstAmount,
                    Sgst = i.SgstAmount
                }).ToList(),

                // B2C invoices AND B2C credit/debit notes are netted per place of supply + rate
                B2cs = lines.Where(l => !l.B2B)
                    .GroupBy(l => new { l.Pos, l.Rate })
                    .OrderBy(g => g.Key.Pos).ThenBy(g => g.Key.Rate)
                    .Select(g => new GstB2csRow
                    {
                        PlaceOfSupply = g.Key.Pos,
                        Rate = g.Key.Rate,
                        TaxableValue = g.Sum(l => l.Taxable),
                        Cgst = g.Sum(l => l.Cgst),
                        Sgst = g.Sum(l => l.Sgst)
                    }).ToList(),

                Cdnr = credits.Where(c => c.Invoice.IsB2B).Select(c => new GstCdnrRow
                {
                    RecipientGstin = c.Invoice.BillToGstin!,
                    ReceiverName = c.Invoice.BillToName,
                    NoteNumber = c.CreditNoteNumber,
                    NoteDate = c.CreditNoteDate,
                    NoteType = "C",
                    OriginalInvoiceNumber = c.Invoice.InvoiceNumber,
                    OriginalInvoiceDate = c.Invoice.InvoiceDate,
                    PlaceOfSupply = Pos(c.Invoice),
                    NoteValue = c.TotalAmount,
                    Rate = c.GstRatePercent,
                    TaxableValue = c.TaxableAmount,
                    Cgst = c.CgstAmount,
                    Sgst = c.SgstAmount
                }).Concat(debits.Where(d => d.Invoice.IsB2B).Select(d => new GstCdnrRow
                {
                    RecipientGstin = d.Invoice.BillToGstin!,
                    ReceiverName = d.Invoice.BillToName,
                    NoteNumber = d.DebitNoteNumber,
                    NoteDate = d.DebitNoteDate,
                    NoteType = "D",
                    OriginalInvoiceNumber = d.Invoice.InvoiceNumber,
                    OriginalInvoiceDate = d.Invoice.InvoiceDate,
                    PlaceOfSupply = Pos(d.Invoice),
                    NoteValue = d.TotalAmount,
                    Rate = d.GstRatePercent,
                    TaxableValue = d.TaxableAmount,
                    Cgst = d.CgstAmount,
                    Sgst = d.SgstAmount
                })).OrderBy(r => r.NoteDate).ThenBy(r => r.NoteNumber).ToList(),

                HsnB2b = Hsn(lines.Where(l => l.B2B)),
                HsnB2c = Hsn(lines.Where(l => !l.B2B)),

                Documents = invoices.GroupBy(i => i.Series).OrderBy(g => g.Key)
                    .SelectMany(g => Docs("Invoices for outward supply", g.Key, g.Select(i => (i.Sequence, i.InvoiceNumber))))
                    .Concat(credits.GroupBy(c => SeriesOf(c.CreditNoteNumber)).OrderBy(g => g.Key)
                        .SelectMany(g => Docs("Credit Note", g.Key, g.Select(c => (c.Sequence, c.CreditNoteNumber)))))
                    .Concat(debits.GroupBy(d => SeriesOf(d.DebitNoteNumber)).OrderBy(g => g.Key)
                        .SelectMany(g => Docs("Debit Note", g.Key, g.Select(d => (d.Sequence, d.DebitNoteNumber)))))
                    .ToList()
            };

            var threeB = new GstTaxTotals
            {
                TaxableValue = lines.Sum(l => l.Taxable),
                Cgst = lines.Sum(l => l.Cgst),
                Sgst = lines.Sum(l => l.Sgst)
            };

            // Cross-check: the GSTR-1 sections must add up to 3.1(a)
            decimal Sign(GstCdnrRow r) => r.NoteType == "C" ? -1 : 1;
            var fromSections = new GstTaxTotals
            {
                TaxableValue = gstr1.B2b.Sum(r => r.TaxableValue) + gstr1.B2cs.Sum(r => r.TaxableValue) + gstr1.Cdnr.Sum(r => Sign(r) * r.TaxableValue),
                Cgst = gstr1.B2b.Sum(r => r.Cgst) + gstr1.B2cs.Sum(r => r.Cgst) + gstr1.Cdnr.Sum(r => Sign(r) * r.Cgst),
                Sgst = gstr1.B2b.Sum(r => r.Sgst) + gstr1.B2cs.Sum(r => r.Sgst) + gstr1.Cdnr.Sum(r => Sign(r) * r.Sgst)
            };

            var warnings = new List<string>();
            if (string.IsNullOrWhiteSpace(_gst.Gstin))
                warnings.Add("Gst:Gstin is not set in appsettings.");
            foreach (var c in credits.Where(c => c.Invoice.InvoiceDate < from))
                warnings.Add($"Credit note {c.CreditNoteNumber} is against {c.Invoice.InvoiceNumber} from an earlier period ({c.Invoice.InvoiceDate:dd-MMM-yyyy}); reported in this period as GST requires.");
            foreach (var d in debits.Where(d => d.Invoice.InvoiceDate < from))
                warnings.Add($"Debit note {d.DebitNoteNumber} is against {d.Invoice.InvoiceNumber} from an earlier period ({d.Invoice.InvoiceDate:dd-MMM-yyyy}); reported in this period as GST requires.");
            foreach (var r in gstr1.B2cs.Where(r => r.TaxableValue < 0))
                warnings.Add($"B2CS {r.PlaceOfSupply} @ {r.Rate:0.##}% is negative ({r.TaxableValue:0.00}): credit notes exceed this period's sales at that rate. Check with your accountant before filing.");

            return new GstReturnSummaryDto
            {
                From = from,
                To = to,
                Gstin = string.IsNullOrWhiteSpace(_gst.Gstin) ? null : _gst.Gstin,
                LegalName = string.IsNullOrWhiteSpace(_hotel.HotelName) ? null : _hotel.HotelName,
                Gstr1 = gstr1,
                Gstr3b = await BuildGstr3bAsync(from, to, lines, threeB, ct),
                Check = new GstReturnCheckDto
                {
                    Reconciles = fromSections.TaxableValue == threeB.TaxableValue && fromSections.Cgst == threeB.Cgst && fromSections.Sgst == threeB.Sgst,
                    FromGstr1Sections = fromSections,
                    FromGstr3b = threeB,
                    Invoices = invoices.Count,
                    CreditNotes = credits.Count,
                    DebitNotes = debits.Count,
                    Warnings = warnings
                }
            };
        }

        public async Task<(string FileName, string Csv)> GetCsvAsync(string section, GstReturnQuery query, CancellationToken ct = default)
        {
            section = section.ToLowerInvariant();
            if (!IGstReturnService.Sections.Contains(section))
                throw new ArgumentException($"Unknown section '{section}'. Use one of: {string.Join(", ", IGstReturnService.Sections)}.");

            var s = await GetSummaryAsync(query, ct);
            var csv = new StringBuilder();
            void Row(params object?[] cells) => csv.AppendLine(string.Join(",", cells.Select(Cell)));

            switch (section)
            {
                case "b2b":
                    Row("GSTIN/UIN of Recipient", "Receiver Name", "Invoice Number", "Invoice date", "Invoice Value", "Place Of Supply",
                        "Reverse Charge", "Applicable % of Tax Rate", "Invoice Type", "E-Commerce GSTIN", "Rate", "Taxable Value", "Cess Amount");
                    foreach (var r in s.Gstr1.B2b)
                        Row(r.RecipientGstin, r.ReceiverName, r.InvoiceNumber, Date(r.InvoiceDate), r.InvoiceValue, r.PlaceOfSupply,
                            r.ReverseCharge, "", r.InvoiceType, "", Rt(r.Rate), r.TaxableValue, r.Cess);
                    break;

                case "b2cs":
                    Row("Type", "Place Of Supply", "Applicable % of Tax Rate", "Rate", "Taxable Value", "Cess Amount", "E-Commerce GSTIN");
                    foreach (var r in s.Gstr1.B2cs)
                        Row(r.Type, r.PlaceOfSupply, "", Rt(r.Rate), r.TaxableValue, r.Cess, "");
                    break;

                case "cdnr":
                    Row("GSTIN/UIN of Recipient", "Receiver Name", "Note Number", "Note Date", "Note Type", "Place Of Supply",
                        "Reverse Charge", "Note Supply Type", "Note Value", "Applicable % of Tax Rate", "Rate", "Taxable Value", "Cess Amount");
                    foreach (var r in s.Gstr1.Cdnr)
                        Row(r.RecipientGstin, r.ReceiverName, r.NoteNumber, Date(r.NoteDate), r.NoteType, r.PlaceOfSupply,
                            r.ReverseCharge, r.NoteSupplyType, r.NoteValue, "", Rt(r.Rate), r.TaxableValue, r.Cess);
                    break;

                case "hsn-b2b":
                case "hsn-b2c":
                    Row("HSN", "Description", "UQC", "Total Quantity", "Total Value", "Rate", "Taxable Value",
                        "Integrated Tax Amount", "Central Tax Amount", "State/UT Tax Amount", "Cess Amount");
                    foreach (var r in section == "hsn-b2b" ? s.Gstr1.HsnB2b : s.Gstr1.HsnB2c)
                        Row(r.Hsn, r.Description, r.Uqc, r.TotalQuantity, r.TotalValue, Rt(r.Rate), r.TaxableValue, r.Igst, r.Cgst, r.Sgst, r.Cess);
                    break;

                case "docs":
                    Row("Nature of Document", "Sr. No. From", "Sr. No. To", "Total Number", "Cancelled");
                    foreach (var r in s.Gstr1.Documents)
                        Row(r.NatureOfDocument, r.FromNumber, r.ToNumber, r.TotalNumber, r.Cancelled);
                    break;
            }

            return ($"gstr1-{section}-{s.From:yyyy-MM-dd}-to-{s.To:yyyy-MM-dd}.csv", csv.ToString());
        }

        // ---------- GSTR-3B Table 4 (ITC) and tax payable ----------

        private async Task<Gstr3bDto> BuildGstr3bAsync(DateOnly from, DateOnly to, List<Line> outward, GstTaxTotals threeB, CancellationToken ct)
        {
            var itc = new ItcTableDto();
            var firstMonth = new DateOnly(from.Year, from.Month, 1);

            // Rule 42 ratio from this period's outward turnover
            var noItcRates = _gst.EffectiveRatesWithoutItc;
            itc.TurnoverWithoutItc = outward.Where(l => noItcRates.Contains(l.Rate)).Sum(l => l.Taxable);
            itc.TotalTurnover = outward.Sum(l => l.Taxable);
            itc.Rule42Ratio = itc.TotalTurnover > 0 ? Math.Round(itc.TurnoverWithoutItc / itc.TotalTurnover, 4) : 0;
            if (itc.TotalTurnover <= 0)
                itc.Notes.Add("No outward turnover in this period, so Rule 42 can't split common ITC; nothing reversed. Check with your accountant.");

            // Claimed this period, and anything that could need a 180-day reversal/reclaim in it
            var bills = await _db.PurchaseBills.AsNoTracking().Include(b => b.Lines).Include(b => b.Supplier)
                .Where(b => b.ItcClaimMonth != null && b.ItcClaimMonth <= to)
                .ToListAsync(ct);

            var claimedNow = bills.Where(b => b.ItcClaimMonth >= firstMonth).ToList();
            itc.BillsClaimed = claimedNow.Count;

            TaxHeads Heads(IEnumerable<Modules.Purchase_Objects.PurchaseLineModel> ls) =>
                new() { Igst = ls.Sum(l => l.IgstAmount), Cgst = ls.Sum(l => l.CgstAmount), Sgst = ls.Sum(l => l.SgstAmount) };
            TaxHeads Share(TaxHeads t, decimal ratio) =>
                new() { Igst = Money(t.Igst * ratio), Cgst = Money(t.Cgst * ratio), Sgst = Money(t.Sgst * ratio) };

            // Eligible part of a bill (what stays claimed after usage-based reversals)
            TaxHeads Eligible(Modules.Purchase_Objects.PurchaseBillModel b) =>
                Heads(b.Lines.Where(l => l.Usage == Modules.Purchase_Objects.ItcUsage.TaxableSupplies))
                + Heads(b.Lines.Where(l => l.Usage == Modules.Purchase_Objects.ItcUsage.Common))
                - Share(Heads(b.Lines.Where(l => l.Usage == Modules.Purchase_Objects.ItcUsage.Common)), itc.Rule42Ratio);

            var allLines = claimedNow.SelectMany(b => b.Lines).ToList();
            var gross = Heads(allLines);
            itc.Reversed4B1 = new ItcReversalDto
            {
                Blocked17_5 = Heads(allLines.Where(l => l.Usage == Modules.Purchase_Objects.ItcUsage.Blocked)),
                UsedForNoItcSupplies = Heads(allLines.Where(l => l.Usage == Modules.Purchase_Objects.ItcUsage.NoItcSupplies)),
                Rule42CommonShare = Share(Heads(allLines.Where(l => l.Usage == Modules.Purchase_Objects.ItcUsage.Common)), itc.Rule42Ratio)
            };

            // Section 16(2) 180-day rule. The reversal happens on the later of (bill date + 180) and the claim month;
            // it's reclaimed in the period the supplier is finally paid.
            var reversed = new TaxHeads();
            var reclaimed = new TaxHeads();
            foreach (var b in bills)
            {
                var deadline = b.PaymentDeadline;
                var unpaidAtDeadline = b.PaidDate is null || b.PaidDate > deadline;
                if (!unpaidAtDeadline) continue;

                var reversalDate = deadline > b.ItcClaimMonth!.Value ? deadline : b.ItcClaimMonth.Value;
                if (reversalDate > to) continue;   // not due yet

                if (reversalDate >= from)
                {
                    reversed += Eligible(b);
                    itc.Notes.Add($"Bill {b.BillNumber} ({b.Supplier.Name}) unpaid 180 days after {b.BillDate:dd-MMM-yyyy}: ITC reversed in 4B(2).");
                }
                if (b.PaidDate is DateOnly paid && paid >= from && paid <= to && paid >= reversalDate)
                {
                    reclaimed += Eligible(b);
                    itc.Notes.Add($"Bill {b.BillNumber} ({b.Supplier.Name}) paid on {paid:dd-MMM-yyyy}: ITC reclaimed (4D(1), included in 4A(5)).");
                }
            }

            itc.AllOtherItc4A5 = gross + reclaimed;
            itc.Reversed4B2 = reversed;
            itc.Reclaimed4D1 = reclaimed;
            itc.NetItc4C = itc.AllOtherItc4A5 - itc.Reversed4B1.Total - itc.Reversed4B2;

            // Registered bills still waiting for GSTR-2B
            itc.PendingGstr2b = (await _db.PurchaseBills.AsNoTracking().Include(b => b.Supplier)
                    .Where(b => b.ItcClaimMonth == null && b.SupplierGstin != null && b.BillDate <= to
                                && b.IgstAmount + b.CgstAmount + b.SgstAmount > 0)
                    .OrderBy(b => b.BillDate).ToListAsync(ct))
                .Select(b => new PendingItcDto
                {
                    PurchaseBillId = b.Id,
                    Supplier = b.Supplier.Name,
                    BillNumber = b.BillNumber,
                    BillDate = b.BillDate,
                    Tax = b.IgstAmount + b.CgstAmount + b.SgstAmount,
                    LastMonthToClaim = $"{int.Parse(b.FinancialYear[..4]) + 1}-11",
                    Lapsed = new DateOnly(int.Parse(b.FinancialYear[..4]) + 1, 11, 30) < firstMonth
                }).ToList();
            foreach (var lapsed in itc.PendingGstr2b.Where(x => x.Lapsed))
                itc.Notes.Add($"ITC of {lapsed.Tax:0.00} on {lapsed.BillNumber} ({lapsed.Supplier}) has lapsed: the last month to claim was {lapsed.LastMonthToClaim}.");

            return new Gstr3bDto
            {
                OutwardTaxableSupplies = threeB,
                Itc = itc,
                TaxPayable = SetOff(new TaxHeads { Igst = 0, Cgst = threeB.Cgst, Sgst = threeB.Sgst }, itc.NetItc4C)
            };
        }

        // Rule 88A: IGST credit is used up first (IGST, then CGST/SGST in any split - we split to pay the
        // least cash), then CGST credit against CGST and SGST credit against SGST. CGST and SGST never cross.
        private static TaxPaymentDto SetOff(TaxHeads liability, TaxHeads credit)
        {
            // Negative net ITC (reversals bigger than this month's credit) is tax to pay under that head
            liability = new TaxHeads
            {
                Igst = Math.Max(0, liability.Igst) + Math.Max(0, -credit.Igst),
                Cgst = Math.Max(0, liability.Cgst) + Math.Max(0, -credit.Cgst),
                Sgst = Math.Max(0, liability.Sgst) + Math.Max(0, -credit.Sgst)
            };
            var p = new TaxPaymentDto { Liability = liability };
            decimal lI = liability.Igst, lC = liability.Cgst, lS = liability.Sgst;
            decimal cI = Math.Max(0, credit.Igst), cC = Math.Max(0, credit.Cgst), cS = Math.Max(0, credit.Sgst);

            p.IgstCreditUsedForIgst = Math.Min(cI, lI); cI -= p.IgstCreditUsedForIgst; lI -= p.IgstCreditUsedForIgst;

            // Point IGST credit at whatever CGST/SGST their own credit can't cover, then anything left
            var needC = Math.Max(0, lC - cC);
            var needS = Math.Max(0, lS - cS);
            var toC = Math.Min(cI, needC); cI -= toC;
            var toS = Math.Min(cI, needS); cI -= toS;
            var extraC = Math.Min(cI, lC - toC); cI -= extraC;
            var extraS = Math.Min(cI, lS - toS); cI -= extraS;
            p.IgstCreditUsedForCgst = toC + extraC; lC -= p.IgstCreditUsedForCgst;
            p.IgstCreditUsedForSgst = toS + extraS; lS -= p.IgstCreditUsedForSgst;

            p.CgstCreditUsedForCgst = Math.Min(cC, lC); cC -= p.CgstCreditUsedForCgst; lC -= p.CgstCreditUsedForCgst;
            p.SgstCreditUsedForSgst = Math.Min(cS, lS); cS -= p.SgstCreditUsedForSgst; lS -= p.SgstCreditUsedForSgst;

            p.PayableInCash = new TaxHeads { Igst = lI, Cgst = lC, Sgst = lS };
            p.CreditCarriedForward = new TaxHeads { Igst = cI, Cgst = cC, Sgst = cS };
            return p;
        }

        private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

        // ---------- Helpers ----------

        private record Line(bool B2B, string Pos, string Sac, decimal Rate, decimal Taxable, decimal Cgst, decimal Sgst);

        private (DateOnly From, DateOnly To) Period(GstReturnQuery q)
        {
            if (!string.IsNullOrWhiteSpace(q.Month))
            {
                if (!DateOnly.TryParseExact(q.Month + "-01", "yyyy-MM-dd", Inv, DateTimeStyles.None, out var first))
                    throw new ArgumentException("Month must look like 2026-12.");
                return (first, first.AddMonths(1).AddDays(-1));
            }

            if (q.From is not null || q.To is not null)
            {
                if (q.From is null || q.To is null) throw new ArgumentException("Give both From and To, or Month.");
                if (q.To < q.From) throw new ArgumentException("To must be on or after From.");
                if (q.To.Value.DayNumber - q.From.Value.DayNumber > 366) throw new ArgumentException("The period can be at most one year.");
                return (q.From.Value, q.To.Value);
            }

            // Default: the current month
            var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
            var start = new DateOnly(today.Year, today.Month, 1);
            return (start, start.AddMonths(1).AddDays(-1));
        }

        // GST portal format: "27-Maharashtra"
        private static string Pos(InvoiceModel i) => $"{i.HotelStateCode}-{i.HotelStateName}";

        private List<GstHsnRow> Hsn(IEnumerable<Line> lines) => lines
            .GroupBy(l => new { l.Sac, l.Rate })
            .OrderBy(g => g.Key.Sac).ThenBy(g => g.Key.Rate)
            .Select(g => new GstHsnRow
            {
                Hsn = g.Key.Sac,
                Description = SacName(g.Key.Sac),
                Rate = g.Key.Rate,
                TaxableValue = g.Sum(l => l.Taxable),
                Cgst = g.Sum(l => l.Cgst),
                Sgst = g.Sum(l => l.Sgst),
                TotalValue = g.Sum(l => l.Taxable + l.Cgst + l.Sgst)
            }).ToList();

        private string SacName(string sac) =>
            sac == _hotel.SacBedroom ? "Room accommodation"
            : sac == _hotel.SacOther ? "Rental of halls / other spaces"
            : _charges.Effective.FirstOrDefault(t => t.SacCode == sac)?.Name ?? "";

        // Table 13 rows for one series: one row per unbroken run of numbers, so "From".."To" always
        // matches "Total Number" (a gap appears if a number in between belongs to another period or year)
        private static IEnumerable<GstDocumentRow> Docs(string nature, string series, IEnumerable<(int Seq, string Number)> docs)
        {
            var ordered = docs.OrderBy(d => d.Seq).ToList();
            var start = 0;
            for (var k = 1; k <= ordered.Count; k++)
            {
                if (k < ordered.Count && ordered[k].Seq == ordered[k - 1].Seq + 1) continue;
                yield return new GstDocumentRow
                {
                    NatureOfDocument = nature,
                    Series = series,
                    FromNumber = ordered[start].Number,
                    ToNumber = ordered[k - 1].Number,
                    TotalNumber = k - start
                };
                start = k;
            }
        }

        private static string SeriesOf(string number) => number.Split('/')[0];

        private static string Date(DateOnly d) => d.ToString("dd-MMM-yyyy", Inv);

        // Rates as the portal expects them: 5, 18, 2.5
        private static string Rt(decimal rate) => rate.ToString("0.##", Inv);

        private static string Cell(object? v)
        {
            var s = v switch
            {
                null => "",
                decimal d => d.ToString("0.00", Inv),
                _ => Convert.ToString(v, Inv) ?? ""
            };
            return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }
}
