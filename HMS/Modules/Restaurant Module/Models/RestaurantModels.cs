using HMS.Models.BaseObjects;
using HMS.Models.Business_Objects.Accomodation_Module;
using HMS.Modules.Security_Objects;

namespace HMS.Modules.Restaurant_Module
{
    // ---------- Menu ----------

    public class MenuItemModel : BaseObject
    {
        public int RestaurantId { get; set; }
        public RestaurantModel Restaurant { get; set; } = null!;

        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;     // "Starters", "Main Course", "Beverages"...
        public string? Description { get; set; }
        public decimal Price { get; set; }                        // before GST
        public bool IsVeg { get; set; }
        public bool IsAvailable { get; set; } = true;             // switch off when sold out
        public int DisplayOrder { get; set; }
        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    }

    // ---------- Tables ----------

    public class RestaurantTableModel : BaseObject
    {
        public int RestaurantId { get; set; }
        public RestaurantModel Restaurant { get; set; } = null!;

        public string TableNumber { get; set; } = string.Empty;  // "T1", "Patio-3"
        public int Seats { get; set; }
        public bool IsActive { get; set; } = true;
    }

    // ---------- Orders ----------

    public enum OrderType
    {
        DineIn,       // at a table (walk-in, or a hotel guest who may charge it to the room)
        RoomService,  // delivered to a checked-in guest's room; always charged to the room
        Takeaway
    }

    public enum OrderStatus
    {
        Open,         // taking items / being prepared
        Settled,      // billed: charged to the room or paid
        Cancelled
    }

    public enum OrderSettlement
    {
        None,
        ChargedToRoom,   // added to the stay as Restaurant charges (billed on the RST invoice at check-out)
        PaidNow          // walk-in / guest paid on the spot: RST invoice issued straight away
    }

    // Kitchen order ticket status of each item
    public enum KitchenStatus
    {
        Pending,
        Preparing,
        Ready,
        Served,
        Cancelled
    }

    public class RestaurantOrderModel : BaseObject
    {
        public int RestaurantId { get; set; }
        public RestaurantModel Restaurant { get; set; } = null!;

        public OrderType Type { get; set; }
        public OrderStatus Status { get; set; } = OrderStatus.Open;

        public int? TableId { get; set; }
        public RestaurantTableModel? Table { get; set; }

        // Hotel guest's stay (room service, or dine-in to be charged to the room)
        public int? BookingId { get; set; }

        public string? GuestName { get; set; }
        public int? Covers { get; set; }                         // number of diners
        public string? Notes { get; set; }

        public List<RestaurantOrderItemModel> Items { get; set; } = new();

        // Discount (manager): taken off the food value before GST
        public Transaction_Objects.DiscountType DiscountType { get; set; } = Transaction_Objects.DiscountType.None;
        public decimal DiscountValue { get; set; }              // percent or flat amount
        public string? DiscountReason { get; set; }

        // Service charge: VOLUNTARY (CCPA guidelines) - only added when the guest agrees
        public bool ServiceChargeAccepted { get; set; }
        public decimal ServiceChargePercent { get; set; }       // rate copied from settings when accepted

        // Filled when settled
        public decimal FoodAmount { get; set; }                 // items before discount / service charge
        public decimal DiscountAmount { get; set; }
        public decimal ServiceChargeAmount { get; set; }
        public OrderSettlement Settlement { get; set; } = OrderSettlement.None;
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string? PaymentMethod { get; set; }              // PaidNow
        public string? PaymentReference { get; set; }
        public int? InvoiceId { get; set; }                     // PaidNow: the RST invoice issued
        public DateTime? SettledOn { get; set; }
        public string? CancelReason { get; set; }

        public int? CreatedByUserId { get; set; }
        public ApplicationUser? CreatedBy { get; set; }
        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    }

    public class RestaurantOrderItemModel : BaseObject
    {
        public int OrderId { get; set; }

        public int MenuItemId { get; set; }
        public MenuItemModel MenuItem { get; set; } = null!;

        // Copied when ordered: later menu price changes don't affect this order
        public string Name { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public bool IsVeg { get; set; }

        public int Quantity { get; set; }
        public string? Notes { get; set; }                       // "less spicy", "no onion"

        public KitchenStatus Status { get; set; } = KitchenStatus.Pending;
        public DateTime OrderedOn { get; set; } = DateTime.UtcNow;
        public DateTime? StatusChangedOn { get; set; }

        public decimal Amount => UnitPrice * Quantity;
    }
}
