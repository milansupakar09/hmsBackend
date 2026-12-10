namespace HMS.Services
{
    // "Charges" section of appsettings.json: the kinds of extra charges staff can post on a stay.
    // Each type gets its own invoice series, SAC code and GST rate. Confirm codes and rates with your accountant:
    //  - Restaurant: 5% (no ITC) normally; 18% if the hotel is a "specified premises" (any room above Rs 7,500/night)
    //  - Damage recovery: commonly billed at 18%; some recoveries may not be a supply at all (CBIC circular 178/2022)
    //  - Laundry / dry cleaning (SAC 999712): 18%
    //  - Spa / physical well-being (SAC 999723): 5% without ITC since 22 Sep 2025 (was 18%)
    public class ChargeSettings
    {
        // (No initial items: the config binder would append to them instead of replacing.)
        public List<ChargeType> Types { get; set; } = new();

        public static readonly List<ChargeType> DefaultTypes = new()
        {
            new ChargeType { Code = "Restaurant", Name = "Restaurant / room service", SacCode = "996331", RatePercent = 5, InvoicePrefix = "RST" },
            new ChargeType { Code = "Damage", Name = "Damage to hotel property", SacCode = "999794", RatePercent = 18, InvoicePrefix = "DMG" },
            new ChargeType { Code = "Laundry", Name = "Laundry / dry cleaning", SacCode = "999712", RatePercent = 18, InvoicePrefix = "LND" },
            new ChargeType { Code = "Spa", Name = "Spa / wellness services", SacCode = "999723", RatePercent = 5, InvoicePrefix = "SPA" }
        };

        public IReadOnlyList<ChargeType> Effective => Types.Count > 0 ? Types : DefaultTypes;

        public ChargeType? Find(string code) =>
            Effective.FirstOrDefault(t => string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase));
    }

    public class ChargeType
    {
        public string Code { get; set; } = string.Empty;          // used in API requests
        public string Name { get; set; } = string.Empty;          // printed on the invoice
        public string SacCode { get; set; } = string.Empty;
        public decimal RatePercent { get; set; }
        public string InvoicePrefix { get; set; } = string.Empty; // own series, e.g. RST/26-27/00001 (max 4 chars)
    }
}
