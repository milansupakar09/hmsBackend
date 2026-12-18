using HMS.Modules.Restaurant_Module.DTOs;

namespace HMS.Services
{
    // Menu, tables, orders, kitchen and sales of the restaurants.
    // Errors: ArgumentException -> 400, InvalidOperationException -> 409. null / false = not found.
    public interface IRestaurantOperationsService
    {
        // Menu
        Task<List<MenuItemResponseDto>?> GetMenuAsync(int restaurantId, MenuQuery query, CancellationToken ct = default);
        Task<MenuItemResponseDto?> GetMenuItemAsync(int restaurantId, int id, CancellationToken ct = default);
        Task<MenuItemResponseDto?> CreateMenuItemAsync(int restaurantId, MenuItemRequestDto request, CancellationToken ct = default);
        Task<MenuImportResultDto?> ImportMenuAsync(int restaurantId, MenuImportRequestDto request, CancellationToken ct = default);
        Task<MenuItemResponseDto?> UpdateMenuItemAsync(int restaurantId, int id, MenuItemRequestDto request, CancellationToken ct = default);
        Task<MenuItemResponseDto?> SetAvailabilityAsync(int restaurantId, int id, bool isAvailable, CancellationToken ct = default);
        Task<bool> DeleteMenuItemAsync(int restaurantId, int id, CancellationToken ct = default);

        // Tables
        Task<List<TableResponseDto>?> GetTablesAsync(int restaurantId, CancellationToken ct = default);
        Task<TableResponseDto?> CreateTableAsync(int restaurantId, TableRequestDto request, CancellationToken ct = default);
        Task<TableResponseDto?> UpdateTableAsync(int restaurantId, int id, TableRequestDto request, CancellationToken ct = default);
        Task<bool> DeleteTableAsync(int restaurantId, int id, CancellationToken ct = default);

        // Orders
        Task<OrderResponseDto> CreateOrderAsync(CreateOrderDto request, int? userId, CancellationToken ct = default);
        Task<OrderResponseDto?> CreateGuestRoomServiceOrderAsync(int customerId, GuestRoomServiceOrderDto request, int? userId, CancellationToken ct = default);
        Task<List<OrderResponseDto>> GetOrdersAsync(OrderQuery query, CancellationToken ct = default);
        Task<OrderResponseDto?> GetOrderAsync(int id, int? customerId = null, CancellationToken ct = default);
        Task<OrderResponseDto?> AddItemsAsync(int orderId, AddItemsDto request, CancellationToken ct = default);
        Task<OrderResponseDto?> CancelItemAsync(int orderId, int itemId, CancellationToken ct = default);
        Task<OrderResponseDto?> SetItemStatusAsync(int orderId, int itemId, Modules.Restaurant_Module.KitchenStatus status, CancellationToken ct = default);
        Task<OrderResponseDto?> SettleAsync(int orderId, SettleOrderDto request, int? userId, CancellationToken ct = default);
        Task<OrderResponseDto?> CancelOrderAsync(int orderId, string reason, CancellationToken ct = default);

        // Bill adjustments on an open order
        Task<OrderResponseDto?> SetDiscountAsync(int orderId, SetOrderDiscountDto request, CancellationToken ct = default);
        Task<OrderResponseDto?> SetServiceChargeAsync(int orderId, bool accepted, CancellationToken ct = default);

        // Kitchen + reports
        Task<List<KitchenTicketDto>?> GetKitchenAsync(int restaurantId, CancellationToken ct = default);
        Task<SalesReportDto?> GetSalesAsync(int restaurantId, DateOnly from, DateOnly to, CancellationToken ct = default);
    }
}
