namespace HMS.Services
{
    // "Invoice" section of appsettings.json: the hotel details printed on every GST invoice.
    // The hotel's GSTIN comes from "Gst:Gstin". Invoices are only issued once these are filled in.
    public class InvoiceSettings
    {
        public string HotelName { get; set; } = string.Empty;    // legal / trade name as registered for GST
        public string? Address { get; set; }
        public string StateName { get; set; } = string.Empty;    // e.g. "Maharashtra"
        public string StateCode { get; set; } = string.Empty;    // e.g. "27" (first 2 digits of the GSTIN)

        // Invoice numbers look like INV/26-27/00001 (GST allows at most 16 characters)
        public string NumberPrefix { get; set; } = "INV";

        // Credit notes have their own series: CN/26-27/00001
        public string CreditNotePrefix { get; set; } = "CN";

        // Debit notes too: DN/26-27/00001
        public string DebitNotePrefix { get; set; } = "DN";

        // SAC codes: confirm with your accountant
        public string SacBedroom { get; set; } = "996311";   // room accommodation in hotels
        public string SacOther { get; set; } = "997212";     // renting of halls / other spaces
    }

    // Writes rupee amounts the way Indian invoices do:
    // 15120.50 -> "Rupees Fifteen Thousand One Hundred Twenty and Fifty Paise Only"
    public static class AmountInWords
    {
        private static readonly string[] Ones =
        {
            "", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten",
            "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen"
        };
        private static readonly string[] Tens = { "", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety" };

        public static string Rupees(decimal amount)
        {
            amount = Math.Round(Math.Abs(amount), 2, MidpointRounding.AwayFromZero);
            var rupees = (long)Math.Floor(amount);
            var paise = (int)((amount - rupees) * 100);

            var words = "Rupees " + (rupees == 0 ? "Zero" : Indian(rupees));
            if (paise > 0) words += " and " + Below100(paise) + " Paise";
            return words + " Only";
        }

        // Indian grouping: crore (10^7), lakh (10^5), thousand, hundred
        private static string Indian(long n)
        {
            var parts = new List<string>();
            if (n >= 10_000_000) { parts.Add(Indian(n / 10_000_000) + " Crore"); n %= 10_000_000; }
            if (n >= 100_000) { parts.Add(Below100((int)(n / 100_000)) + " Lakh"); n %= 100_000; }
            if (n >= 1_000) { parts.Add(Below100((int)(n / 1_000)) + " Thousand"); n %= 1_000; }
            if (n >= 100) { parts.Add(Ones[n / 100] + " Hundred"); n %= 100; }
            if (n > 0) parts.Add(Below100((int)n));
            return string.Join(" ", parts);
        }

        private static string Below100(int n) =>
            n < 20 ? Ones[n] : Tens[n / 10] + (n % 10 > 0 ? " " + Ones[n % 10] : "");
    }
}
