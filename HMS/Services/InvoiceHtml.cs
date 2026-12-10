using System.Globalization;
using System.Net;
using HMS.Modules.Transaction_Objects.DTOs;

namespace HMS.Services
{
    // Printable GST tax invoice. Open in a browser and Print / Save as PDF.
    public static class InvoiceHtml
    {
        private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");

        private static string E(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
        private static string M(decimal v) => v.ToString("N2", India);           // 1,51,200.00
        private static string P(decimal v) => v.ToString("0.##", India) + "%";

        // Shared by invoices and credit notes
        private const string Css = """
<style>
  body { font-family: Arial, Helvetica, sans-serif; font-size: 13px; color: #111; margin: 24px; }
  .sheet { max-width: 800px; margin: 0 auto; border: 1px solid #444; padding: 20px; }
  h1 { font-size: 20px; text-align: center; margin: 0 0 4px; letter-spacing: 1px; }
  .sub { text-align: center; color: #555; margin-bottom: 16px; }
  .grid { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; margin-bottom: 14px; }
  .box { border: 1px solid #bbb; padding: 10px; }
  .box h3 { font-size: 12px; text-transform: uppercase; color: #555; margin: 0 0 6px; }
  table { width: 100%; border-collapse: collapse; margin-top: 8px; }
  th, td { border: 1px solid #bbb; padding: 6px 8px; vertical-align: top; }
  th { background: #f2f2f2; text-align: left; }
  .r { text-align: right; white-space: nowrap; }
  .total td { font-weight: bold; background: #f7f7f7; }
  .words { margin-top: 10px; font-style: italic; }
  .foot { display: flex; justify-content: space-between; margin-top: 30px; }
  .sign { text-align: right; }
  .sign .line { margin-top: 48px; border-top: 1px solid #444; padding-top: 4px; }
  .muted { color: #666; font-size: 12px; }
  @media print { body { margin: 0; } .sheet { border: none; } }
</style>
""";

        // ---------- Credit and debit notes (same layout) ----------

        public static string RenderCreditNote(CreditNoteResponseDto c) => RenderNote(new NoteDoc(
            "CREDIT NOTE", "Credit Note", c.CreditNoteNumber, c.CreditNoteDate, "Reason for credit",
            "Taxable value reduced", "Total credit", c.InvoiceNumber, c.InvoiceDate, c.Reason,
            c.HotelName, c.HotelAddress, c.HotelGstin, c.HotelState, c.BillToName, c.BillToAddress, c.BillToGstin,
            c.IsB2B, c.PlaceOfSupply, c.SacCode, c.TaxableAmount, c.CgstRatePercent, c.SgstRatePercent,
            c.CgstAmount, c.SgstAmount, c.TotalAmount, c.TotalInWords));

        public static string RenderDebitNote(DebitNoteResponseDto d) => RenderNote(new NoteDoc(
            "DEBIT NOTE", "Debit Note", d.DebitNoteNumber, d.DebitNoteDate, "Reason for debit",
            "Taxable value added", "Total debit", d.InvoiceNumber, d.InvoiceDate, d.Reason,
            d.HotelName, d.HotelAddress, d.HotelGstin, d.HotelState, d.BillToName, d.BillToAddress, d.BillToGstin,
            d.IsB2B, d.PlaceOfSupply, d.SacCode, d.TaxableAmount, d.CgstRatePercent, d.SgstRatePercent,
            d.CgstAmount, d.SgstAmount, d.TotalAmount, d.TotalInWords));

        private record NoteDoc(
            string Heading, string Kind, string Number, DateOnly Date, string ReasonHeader,
            string TaxableLabel, string TotalLabel, string InvoiceNumber, DateOnly InvoiceDate, string Reason,
            string HotelName, string? HotelAddress, string HotelGstin, string HotelState,
            string BillToName, string? BillToAddress, string? BillToGstin,
            bool IsB2B, string PlaceOfSupply, string SacCode, decimal Taxable, decimal CgstRate, decimal SgstRate,
            decimal Cgst, decimal Sgst, decimal Total, string TotalInWords);

        private static string RenderNote(NoteDoc n) => $$"""
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>{{n.Kind}} {{E(n.Number)}}</title>
{{Css}}
</head>
<body>
<div class="sheet">
  <h1>{{n.Heading}}</h1>
  <div class="sub">Issued under section 34 of the CGST Act &middot; {{(n.IsB2B ? "B2B" : "B2C")}}</div>

  <div class="grid">
    <div class="box">
      <h3>Supplier</h3>
      <strong>{{E(n.HotelName)}}</strong><br>
      {{E(n.HotelAddress)}}<br>
      GSTIN: <strong>{{E(n.HotelGstin)}}</strong><br>
      State: {{E(n.HotelState)}}
    </div>
    <div class="box">
      <h3>{{n.Kind}}</h3>
      {{n.Kind}} No: <strong>{{E(n.Number)}}</strong><br>
      Date: {{n.Date.ToString("dd-MMM-yyyy", India)}}<br>
      Against invoice: <strong>{{E(n.InvoiceNumber)}}</strong> dated {{n.InvoiceDate.ToString("dd-MMM-yyyy", India)}}<br>
      Place of supply: {{E(n.PlaceOfSupply)}}<br>
      Reverse charge: No
    </div>
  </div>

  <div class="box">
    <h3>Recipient</h3>
    <strong>{{E(n.BillToName)}}</strong><br>
    {{E(n.BillToAddress)}}{{(string.IsNullOrEmpty(n.BillToAddress) ? "" : "<br>")}}
    GSTIN: {{(string.IsNullOrEmpty(n.BillToGstin) ? "Unregistered" : $"<strong>{E(n.BillToGstin)}</strong>")}}
  </div>

  <table>
    <thead>
      <tr><th>#</th><th>{{n.ReasonHeader}}</th><th>SAC</th><th class="r">Amount (&#8377;)</th></tr>
    </thead>
    <tbody>
      <tr><td>1</td><td>{{E(n.Reason)}}</td><td>{{E(n.SacCode)}}</td><td class="r">{{M(n.Taxable)}}</td></tr>
      <tr><td colspan="3">{{n.TaxableLabel}}</td><td class="r">{{M(n.Taxable)}}</td></tr>
      <tr><td colspan="3">CGST @ {{P(n.CgstRate)}}</td><td class="r">{{M(n.Cgst)}}</td></tr>
      <tr><td colspan="3">SGST @ {{P(n.SgstRate)}}</td><td class="r">{{M(n.Sgst)}}</td></tr>
      <tr class="total"><td colspan="3">{{n.TotalLabel}}</td><td class="r">{{M(n.Total)}}</td></tr>
    </tbody>
  </table>

  <div class="words">{{E(n.TotalInWords)}}</div>

  <div class="foot">
    <div class="muted">This is a computer-generated {{n.Kind.ToLowerInvariant()}}.</div>
    <div class="sign">For {{E(n.HotelName)}}<div class="line">Authorised Signatory</div></div>
  </div>
</div>
</body>
</html>
""";


        public static string Render(InvoiceResponseDto i)
        {
            var discountRow = i.DiscountAmount > 0
                ? $"<tr><td colspan=\"5\">Less: discount{(string.IsNullOrEmpty(i.DiscountReason) ? "" : $" ({E(i.DiscountReason)})")}</td><td class=\"r\">-{M(i.DiscountAmount)}</td></tr>"
                : "";

            // Room invoice: one line for the stay. Charges invoice: one line per charge.
            var isCharges = i.Kind == Modules.Transaction_Objects.InvoiceKind.Charges;
            var headRow = isCharges
                ? "<tr><th>#</th><th>Date &middot; Description</th><th>SAC</th><th class=\"r\">Qty</th><th class=\"r\">Rate</th><th class=\"r\">Amount (&#8377;)</th></tr>"
                : "<tr><th>#</th><th>Description</th><th>SAC</th><th class=\"r\">Nights</th><th class=\"r\">Rate</th><th class=\"r\">Amount (&#8377;)</th></tr>";
            var itemRows = isCharges
                ? string.Concat(i.Lines.Select((l, n) =>
                    $"<tr><td>{n + 1}</td><td>{l.ChargeDate.ToString("dd-MMM", India)} &middot; {E(l.Description)}</td><td>{E(l.SacCode)}</td>" +
                    $"<td class=\"r\">{l.Quantity.ToString("0.##", India)}</td><td class=\"r\">{M(l.UnitPrice)}</td><td class=\"r\">{M(l.TaxableAmount)}</td></tr>"))
                : $"<tr><td>1</td><td>{E(i.Description)}</td><td>{E(i.SacCode)}</td>" +
                  $"<td class=\"r\">{i.Nights}</td><td class=\"r\">{M(i.RatePerNight)}</td><td class=\"r\">{M(i.Subtotal)}</td></tr>";
            // Payments are recorded per stay, so they're shown on the room invoice only
            var paymentRows = isCharges ? "" :
                $"<tr><td colspan=\"5\">Amount received</td><td class=\"r\">{M(i.AmountPaid)}</td></tr>" +
                $"<tr><td colspan=\"5\">{(i.Balance < 0 ? "Refund due to guest" : "Balance due")}</td><td class=\"r\">{M(Math.Abs(i.Balance))}</td></tr>";
            var subtitle = isCharges ? E(i.Description.Split(':')[0]) + " &middot; " : "";

            return $$"""
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>Tax Invoice {{E(i.InvoiceNumber)}}</title>
{{Css}}
</head>
<body>
<div class="sheet">
  <h1>TAX INVOICE</h1>
  <div class="sub">{{subtitle}}{{(i.IsB2B ? "B2B" : "B2C")}} &middot; Original for recipient</div>

  <div class="grid">
    <div class="box">
      <h3>Supplier</h3>
      <strong>{{E(i.HotelName)}}</strong><br>
      {{E(i.HotelAddress)}}<br>
      GSTIN: <strong>{{E(i.HotelGstin)}}</strong><br>
      State: {{E(i.HotelState)}}
    </div>
    <div class="box">
      <h3>Invoice</h3>
      Invoice No: <strong>{{E(i.InvoiceNumber)}}</strong><br>
      Invoice Date: {{i.InvoiceDate.ToString("dd-MMM-yyyy", India)}}<br>
      {{(i.BookingId is int bookingNo ? $"Booking: #{bookingNo}<br>" : "Walk-in restaurant bill<br>")}}
      Place of supply: {{E(i.PlaceOfSupply)}}<br>
      Reverse charge: No
    </div>
  </div>

  <div class="box">
    <h3>Bill to</h3>
    <strong>{{E(i.BillToName)}}</strong><br>
    {{E(i.BillToAddress)}}{{(string.IsNullOrEmpty(i.BillToAddress) ? "" : "<br>")}}
    Phone: {{E(i.BillToPhone)}}<br>
    GSTIN: {{(string.IsNullOrEmpty(i.BillToGstin) ? "Unregistered" : $"<strong>{E(i.BillToGstin)}</strong>")}}
  </div>

  <table>
    <thead>
      {{headRow}}
    </thead>
    <tbody>
      {{itemRows}}
      {{discountRow}}
      <tr><td colspan="5">Taxable value</td><td class="r">{{M(i.TaxableAmount)}}</td></tr>
      <tr><td colspan="5">CGST @ {{P(i.CgstRatePercent)}}</td><td class="r">{{M(i.CgstAmount)}}</td></tr>
      <tr><td colspan="5">SGST @ {{P(i.SgstRatePercent)}}</td><td class="r">{{M(i.SgstAmount)}}</td></tr>
      <tr class="total"><td colspan="5">Invoice total</td><td class="r">{{M(i.TotalAmount)}}</td></tr>
      {{paymentRows}}
    </tbody>
  </table>

  <div class="words">{{E(i.TotalInWords)}}</div>

  <div class="foot">
    <div class="muted">This is a computer-generated invoice.<br>Thank you for staying with us.</div>
    <div class="sign">For {{E(i.HotelName)}}<div class="line">Authorised Signatory</div></div>
  </div>
</div>
</body>
</html>
""";
        }
    }
}
