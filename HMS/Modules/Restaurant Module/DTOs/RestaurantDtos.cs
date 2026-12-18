using System.ComponentModel.DataAnnotations;
using HMS.Modules.Transaction_Objects;

namespace HMS.Modules.Restaurant_Module.DTOs
{
    // ---------- Menu ----------

    public class MenuItemRequestDto
    {
        [Required, StringLength(100, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        [Required, StringLength(50, MinimumLength = 2)]
        public string Category { get; set; } = string.Empty;

        [StringLength(300)] public string? Description { get; set; }

        // Before GST
        [Required, Range(typeof(decimal), "0.01", "1000000")]
        public decimal? Price { get; set; }

        public bool IsVeg { get; set; }
        public bool IsAvailable { get; set; } = true;
        [Range(0, 10000)] public int DisplayOrder { get; set; }
    }

    // POST api/restaurants/5/menu/import  { "updateExisting": true, "items": [ { "row": 2, "name": "Paneer Tikka", "category": "Starters", "price": 280, "isVeg": true } ] }
    // All rows are saved together or not at all. An item whose name is already on the menu is updated
    // when updateExisting is true, otherwise left as it is (counted as skipped).
    public class MenuImportRequestDto
    {
        [Required, MinLength(1), MaxLength(1000)]
        public List<MenuImportItemDto> Items { get; set; } = new();

        public bool UpdateExisting { get; set; }
    }

    public class MenuImportItemDto : MenuItemRequestDto
    {
        // Line number in the uploaded file, used in error messages (optional)
        public int? Row { get; set; }
    }

    public class MenuImportResultDto
    {
        public int Created { get; set; }
        public int Updated { get; set; }
        public int Skipped { get; set; }
    }

    public class MenuItemResponseDto
    {
        public int Id { get; set; }
        public int RestaurantId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal Price { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal PriceWithGst { get; set; }
        public bool IsVeg { get; set; }
        public bool IsAvailable { get; set; }
        public int DisplayOrder { get; set; }
    }

    public class MenuQuery
    {
        public string? Category { get; set; }
        public string? Search { get; set; }
        public bool VegOnly { get; set; }
        public bool AvailableOnly { get; set; }
    }

    public class AvailabilityDto
    {
        public bool IsAvailable { get; set; }
    }

    // ---------- Tables ----------

    public class TableRequestDto
    {
        [Required, StringLength(10, MinimumLength = 1)]
        public string TableNumber { get; set; } = string.Empty;

        [Range(1, 50)] public int Seats { get; set; } = 4;
        public bool IsActive { get; set; } = true;
    }

    public class TableResponseDto
    {
        public int Id { get; set; }
        public int RestaurantId { get; set; }
        public string TableNumber { get; set; } = string.Empty;
        public int Seats { get; set; }
        public bool IsActive { get; set; }
        public bool IsOccupied => OpenOrderId.HasValue;
        public int? OpenOrderId { get; set; }
    }

    // ---------- Orders ----------

    public class OrderItemRequestDto
    {
        [Required] public int? MenuItemId { get; set; }
        [Range(1, 100)] public int Quantity { get; set; } = 1;
        [StringLength(200)] public string? Notes { get; set; }
    }

    // POST api/restaurant-orders
    //   dine-in:      { "restaurantId": 5, "type": 0, "tableId": 2, "covers": 3, "items": [ { "menuItemId": 1, "quantity": 2 } ] }
    //   room service: { "restaurantId": 5, "type": 1, "bookingId": 12, "items": [...] }
    //   takeaway:     { "restaurantId": 5, "type": 2, "guestName": "Ravi", "items": [...] }
    public class CreateOrderDto
    {
        [Required] public int? RestaurantId { get; set; }

        [EnumDataType(typeof(OrderType))]
        public OrderType Type { get; set; } = OrderType.DineIn;

        public int? TableId { get; set; }             // dine-in
        public int? BookingId { get; set; }           // room service (required) or a hotel guest dining in
        [StringLength(100)] public string? GuestName { get; set; }
        [Range(1, 50)] public int? Covers { get; set; }
        [StringLength(300)] public string? Notes { get; set; }

        [MinLength(1), MaxLength(50)]
        public List<OrderItemRequestDto> Items { get; set; } = new();
    }

    // POST api/restaurant-orders/my  (a checked-in guest ordering room service for themselves)
    public class GuestRoomServiceOrderDto
    {
        [Required] public int? RestaurantId { get; set; }
        [StringLength(300)] public string? Notes { get; set; }

        [MinLength(1), MaxLength(30)]
        public List<OrderItemRequestDto> Items { get; set; } = new();
    }

    public class AddItemsDto
    {
        [MinLength(1), MaxLength(50)]
        public List<OrderItemRequestDto> Items { get; set; } = new();
    }

    // PUT api/restaurant-orders/{id}/items/{itemId}/status  { "status": 1 }  (Preparing=1, Ready=2, Served=3)
    public class ItemStatusDto
    {
        [EnumDataType(typeof(KitchenStatus))]
        public KitchenStatus Status { get; set; }
    }

    public enum SettleMode
    {
        ChargeToRoom,   // hotel guest: added to the stay, billed on the RST invoice at check-out
        PayNow          // paid on the spot: RST invoice issued now
    }

    // POST api/restaurant-orders/{id}/settle
    //   { "mode": 0 }                                                   -> charge to the guest's room
    //   { "mode": 1, "paymentMethod": 2, "paymentReference": "UPI-77" } -> pay now
    //   B2B walk-in: add "billToName", "companyName", "billToGstin"
    public class SettleOrderDto
    {
        [EnumDataType(typeof(SettleMode))]
        public SettleMode Mode { get; set; }

        [EnumDataType(typeof(PaymentMethod))]
        public PaymentMethod? PaymentMethod { get; set; }
        [StringLength(100)] public string? PaymentReference { get; set; }

        [StringLength(100)] public string? BillToName { get; set; }
        [StringLength(20)] public string? BillToPhone { get; set; }
        [StringLength(150)] public string? CompanyName { get; set; }
        [RegularExpression(Master_Objects.Customer_Objects.DTOs.GstinFormat.Pattern, ErrorMessage = Master_Objects.Customer_Objects.DTOs.GstinFormat.Message)]
        public string? BillToGstin { get; set; }
    }

    // PUT api/restaurant-orders/{id}/discount
    //   { "type": 1, "value": 10, "reason": "Regular guest" }   -> 10% off the food
    //   { "type": 2, "value": 200, "reason": "Long wait" }      -> 200 off
    //   { "type": 0 }                                           -> remove
    public class SetOrderDiscountDto
    {
        [EnumDataType(typeof(DiscountType))]
        public DiscountType Type { get; set; }

        [Range(typeof(decimal), "0", "1000000")]
        public decimal? Value { get; set; }

        [StringLength(200)]
        public string? Reason { get; set; }
    }

    // PUT api/restaurant-orders/{id}/service-charge  { "accepted": true }
    // Only after the guest has agreed: service charge is voluntary (CCPA guidelines)
    public class ServiceChargeDto
    {
        public bool Accepted { get; set; }
    }

    public class CancelOrderDto
    {
        [Required, StringLength(200, MinimumLength = 3)]
        public string Reason { get; set; } = string.Empty;
    }

    public class OrderQuery
    {
        public int? RestaurantId { get; set; }
        public OrderStatus? Status { get; set; }
        public OrderType? Type { get; set; }
        public DateOnly? Date { get; set; }            // local day the order was opened
        public int? BookingId { get; set; }
    }

    public class OrderItemResponseDto
    {
        public int Id { get; set; }
        public int MenuItemId { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsVeg { get; set; }
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }
        public decimal Amount { get; set; }
        public string? Notes { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime OrderedOn { get; set; }
        public DateTime? StatusChangedOn { get; set; }
    }

    public class OrderResponseDto
    {
        public int Id { get; set; }
        public int RestaurantId { get; set; }
        public string RestaurantName { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int? TableId { get; set; }
        public string? TableNumber { get; set; }
        public int? BookingId { get; set; }
        public string? GuestName { get; set; }
        public int? Covers { get; set; }
        public string? Notes { get; set; }
        public List<OrderItemResponseDto> Items { get; set; } = new();

        // Discount / service charge chosen for this bill
        public string DiscountType { get; set; } = string.Empty;
        public decimal DiscountValue { get; set; }
        public string? DiscountReason { get; set; }
        public bool ServiceChargeAccepted { get; set; }
        public decimal ServiceChargePercent { get; set; }

        // Bill preview for an open order (cancelled items excluded), worked out exactly as settling would:
        // Subtotal - Discount + ServiceCharge = Taxable; + GST = Total
        public decimal Subtotal { get; set; }
        public decimal EstimatedDiscount { get; set; }
        public decimal EstimatedServiceCharge { get; set; }
        public decimal EstimatedTaxable { get; set; }
        public decimal GstRatePercent { get; set; }
        public decimal EstimatedGst { get; set; }
        public decimal EstimatedTotal { get; set; }

        // Final amounts once settled
        public string Settlement { get; set; } = string.Empty;
        public decimal FoodAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal ServiceChargeAmount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string? PaymentMethod { get; set; }
        public string? PaymentReference { get; set; }
        public int? InvoiceId { get; set; }
        public string? InvoiceNumber { get; set; }
        public string? CancelReason { get; set; }
        public DateTime CreatedOn { get; set; }
        public DateTime? SettledOn { get; set; }
    }

    // Kitchen display: one ticket per open order with items still to make / serve
    public class KitchenTicketDto
    {
        public int OrderId { get; set; }
        public string Type { get; set; } = string.Empty;
        public string? TableNumber { get; set; }
        public int? BookingId { get; set; }
        public string? RoomNumber { get; set; }
        public string? GuestName { get; set; }
        public DateTime OldestItemOrderedOn { get; set; }
        public int WaitingMinutes { get; set; }
        public List<OrderItemResponseDto> Items { get; set; } = new();
    }

    // ---------- Sales report ----------

    public class SalesReportDto
    {
        public int RestaurantId { get; set; }
        public string RestaurantName { get; set; } = string.Empty;
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }

        public int SettledOrders { get; set; }
        public int CancelledOrders { get; set; }
        public int Covers { get; set; }
        public decimal FoodAmount { get; set; }                  // menu value of what was served
        public decimal DiscountAmount { get; set; }
        public int DiscountedOrders { get; set; }
        public decimal ServiceChargeAmount { get; set; }
        public int OrdersWithServiceCharge { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal AverageOrderValue { get; set; }

        public Dictionary<string, decimal> TotalByOrderType { get; set; } = new();
        public Dictionary<string, decimal> TotalBySettlement { get; set; } = new();   // ChargedToRoom vs PaidNow
        public Dictionary<string, decimal> PaidNowByMethod { get; set; } = new();     // cash-up for the counter
        public List<TopItemDto> TopItems { get; set; } = new();
    }

    public class TopItemDto
    {
        public string Name { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal Amount { get; set; }
    }
}
