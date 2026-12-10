using HMS.Models.AccomodationModule;
using HMS.Modules.Transaction_Objects;
using Microsoft.Extensions.Options;

namespace HMS.Services
{
    // "Gst" section of appsettings.json. Rates change with GST Council decisions;
    // confirm them with your accountant and update the config, no code change needed.
    public class GstSettings
    {
        // Hotel's GST number, printed on bills
        public string? Gstin { get; set; }

        // Bedrooms: the slab is picked by the per-night price AFTER discount.
        // Checked in order; the first slab whose UpToPerNight covers the price wins (null = no upper limit).
        // (No initial items here: the config binder would append to them instead of replacing.)
        public List<GstSlab> AccommodationSlabs { get; set; } = new();

        // Used when the config has no slabs: up to 7,500/night 5%, above 18% (rules from 22 Sep 2025)
        public static readonly List<GstSlab> DefaultAccommodationSlabs = new()
        {
            new GstSlab { UpToPerNight = 7500, RatePercent = 5 },
            new GstSlab { UpToPerNight = null, RatePercent = 18 }
        };

        // Meeting halls, party halls, offices, restaurant rooms
        public decimal OtherRoomRatePercent { get; set; } = 18;

        // Outward GST rates taxed "without ITC" (since 22 Sep 2025: 5% rooms, restaurant, spa).
        // Turnover at these rates decides the Rule 42 reversal of common input tax credit.
        // (No initial items here: the config binder would append to them.)
        public List<decimal> RatesWithoutItc { get; set; } = new();

        public IReadOnlyList<decimal> EffectiveRatesWithoutItc => RatesWithoutItc.Count > 0 ? RatesWithoutItc : new List<decimal> { 5 };
    }

    public class GstSlab
    {
        public decimal? UpToPerNight { get; set; }
        public decimal RatePercent { get; set; }
    }

    // A price breakdown for a stay
    public record PriceQuote(
        decimal Subtotal, decimal DiscountAmount, decimal TaxableAmount,
        decimal GstRatePercent, decimal CgstAmount, decimal SgstAmount, decimal Total)
    {
        public decimal GstAmount => CgstAmount + SgstAmount;
    }

    // All money maths for bookings lives here:
    //   Subtotal = RatePerNight x Nights
    //   Discount (percent of subtotal, or a flat amount capped at the subtotal)
    //   Taxable  = Subtotal - Discount
    //   GST      = Taxable x rate, split equally into CGST + SGST (hotel stays are always intra-state)
    //   Total    = Taxable + GST
    public class BookingPricing
    {
        private readonly GstSettings _gst;

        private readonly List<GstSlab> _slabs;

        public BookingPricing(IOptions<GstSettings> gst)
        {
            _gst = gst.Value;
            _slabs = _gst.AccommodationSlabs.Count > 0 ? _gst.AccommodationSlabs : GstSettings.DefaultAccommodationSlabs;
        }

        public string? Gstin => _gst.Gstin;

        public PriceQuote Quote(decimal ratePerNight, int nights, RoomCategory category,
                                DiscountType discountType = DiscountType.None, decimal discountValue = 0)
        {
            if (nights <= 0) return new PriceQuote(0, 0, 0, 0, 0, 0, 0);

            var subtotal = Money(ratePerNight * nights);

            var discount = discountType switch
            {
                DiscountType.Percent => Money(subtotal * Math.Clamp(discountValue, 0, 100) / 100),
                DiscountType.Amount => Math.Min(Money(discountValue), subtotal),
                _ => 0m
            };

            var taxable = subtotal - discount;
            var rate = GstRate(category, taxable / nights);
            var gst = Money(taxable * rate / 100);
            var cgst = Money(gst / 2);
            var sgst = gst - cgst; // any odd paisa goes to SGST so the halves always add up

            return new PriceQuote(subtotal, discount, taxable, rate, cgst, sgst, taxable + gst);
        }

        // Re-prices a booking after dates/room/discount change. Cancelled bookings cost nothing.
        public void Apply(BookingModel booking, RoomCategory category)
        {
            var q = booking.Status == BookingStatus.Cancelled
                ? new PriceQuote(0, 0, 0, 0, 0, 0, 0)
                : Quote(booking.RatePerNight, booking.Nights, category, booking.DiscountType, booking.DiscountValue);

            booking.DiscountAmount = q.DiscountAmount;
            booking.GstRatePercent = q.GstRatePercent;
            booking.CgstAmount = q.CgstAmount;
            booking.SgstAmount = q.SgstAmount;
            booking.TotalAmount = q.Total;
        }

        private decimal GstRate(RoomCategory category, decimal perNight)
        {
            if (category != RoomCategory.Bedroom)
                return _gst.OtherRoomRatePercent;

            foreach (var slab in _slabs)
                if (slab.UpToPerNight is null || perNight <= slab.UpToPerNight)
                    return slab.RatePercent;

            return _slabs[^1].RatePercent;
        }

        private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
