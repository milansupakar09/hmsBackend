namespace HMS.Services
{
    // "Restaurant" section of appsettings.json
    public class RestaurantSettings
    {
        // Service charge rate offered to the guest. Under the CCPA guidelines it must be VOLUNTARY:
        // never added automatically, only when the guest agrees (PUT api/restaurant-orders/{id}/service-charge).
        // 0 = the restaurant doesn't offer service charge at all.
        public decimal ServiceChargePercent { get; set; } = 5;

        // Largest percent discount allowed on a restaurant bill (flat discounts are capped at the food value)
        public decimal MaxDiscountPercent { get; set; } = 50;
    }
}
