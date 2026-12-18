using HMS.Models.Business_Objects.Accomodation_Module;
using HMS.Modules.Restaurant_Module;
using HMS.Modules.Restaurant_Module.DTOs;
using HMS.Modules.Transaction_Objects;
using HMS.Services.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HMS.Services
{
    public class RestaurantOperationsService : IRestaurantOperationsService
    {
        // Charge type used for food bills (appsettings Charges:Types): its SAC, GST rate and RST invoice series
        public const string ChargeTypeCode = "Restaurant";

        private readonly IDbContextService _db;
        private readonly IInvoiceService _invoices;
        private readonly INotificationService _notify;
        private readonly ChargeSettings _charges;
        private readonly RestaurantSettings _settings;
        private readonly TimeProvider _time;
        private readonly ILoggerService<RestaurantOperationsService> _logger;

        public RestaurantOperationsService(IDbContextService db, IInvoiceService invoices, INotificationService notify,
                                           IOptions<ChargeSettings> charges, IOptions<RestaurantSettings> settings,
                                           TimeProvider time, ILoggerService<RestaurantOperationsService> logger)
        {
            _settings = settings.Value;
            _db = db;
            _invoices = invoices;
            _notify = notify;
            _charges = charges.Value;
            _time = time;
            _logger = logger;
        }

        private DateTimeOffset LocalNow => _time.GetLocalNow();
        private DateOnly Today => DateOnly.FromDateTime(LocalNow.DateTime);
        private decimal GstRate => _charges.Find(ChargeTypeCode)?.RatePercent ?? 0;

        private Task<RestaurantModel?> RestaurantAsync(int id, CancellationToken ct) =>
            _db.Set<RestaurantModel>().FirstOrDefaultAsync(r => r.Id == id, ct);

        // =====================================================================
        // Menu
        // =====================================================================

        public async Task<List<MenuItemResponseDto>?> GetMenuAsync(int restaurantId, MenuQuery q, CancellationToken ct = default)
        {
            if (await RestaurantAsync(restaurantId, ct) is null) return null;

            var query = _db.MenuItems.AsNoTracking().Where(m => m.RestaurantId == restaurantId);
            if (!string.IsNullOrWhiteSpace(q.Category)) query = query.Where(m => m.Category == q.Category);
            if (!string.IsNullOrWhiteSpace(q.Search)) query = query.Where(m => m.Name.Contains(q.Search) || (m.Description != null && m.Description.Contains(q.Search)));
            if (q.VegOnly) query = query.Where(m => m.IsVeg);
            if (q.AvailableOnly) query = query.Where(m => m.IsAvailable);

            return (await query.OrderBy(m => m.Category).ThenBy(m => m.DisplayOrder).ThenBy(m => m.Name).ToListAsync(ct))
                .Select(ToResponse).ToList();
        }

        public async Task<MenuItemResponseDto?> GetMenuItemAsync(int restaurantId, int id, CancellationToken ct = default) =>
            (await _db.MenuItems.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurantId, ct)) is { } m ? ToResponse(m) : null;

        public async Task<MenuItemResponseDto?> CreateMenuItemAsync(int restaurantId, MenuItemRequestDto r, CancellationToken ct = default)
        {
            if (await RestaurantAsync(restaurantId, ct) is null) return null;
            await EnsureUniqueNameAsync(restaurantId, r.Name, null, ct);

            var item = new MenuItemModel { RestaurantId = restaurantId };
            Apply(r, item);
            _db.MenuItems.Add(item);
            await _db.SaveChangesAsync(ct);
            return ToResponse(item);
        }

        // Bulk add/update from a CSV import. Names are matched case-insensitively (like the unique index).
        // Saved in one SaveChanges, so either every row goes in or none does.
        public async Task<MenuImportResultDto?> ImportMenuAsync(int restaurantId, MenuImportRequestDto r, CancellationToken ct = default)
        {
            if (await RestaurantAsync(restaurantId, ct) is null) return null;

            string RowOf(int i) => (r.Items[i].Row ?? i + 1).ToString();
            var errors = new List<string>();
            var firstRow = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < r.Items.Count; i++)
            {
                var name = r.Items[i].Name.Trim();
                if (firstRow.TryGetValue(name, out var first)) errors.Add($"Row {RowOf(i)}: '{name}' is already on row {first} of the file.");
                else firstRow[name] = RowOf(i);
            }
            if (errors.Count > 0)
                throw new ArgumentException(string.Join(" ", errors.Take(10)) + (errors.Count > 10 ? $" (and {errors.Count - 10} more)" : ""));

            var existing = (await _db.MenuItems.Where(m => m.RestaurantId == restaurantId).ToListAsync(ct))
                .GroupBy(m => m.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var result = new MenuImportResultDto();
            foreach (var item in r.Items)
            {
                if (existing.TryGetValue(item.Name.Trim(), out var current))
                {
                    if (!r.UpdateExisting) { result.Skipped++; continue; }
                    Apply(item, current);   // open orders keep the price they were ordered at
                    result.Updated++;
                }
                else
                {
                    var created = new MenuItemModel { RestaurantId = restaurantId };
                    Apply(item, created);
                    _db.MenuItems.Add(created);
                    result.Created++;
                }
            }
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation($"Menu import for restaurant {restaurantId}: {result.Created} added, {result.Updated} updated, {result.Skipped} skipped");
            return result;
        }

        public async Task<MenuItemResponseDto?> UpdateMenuItemAsync(int restaurantId, int id, MenuItemRequestDto r, CancellationToken ct = default)
        {
            var item = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurantId, ct);
            if (item is null) return null;
            await EnsureUniqueNameAsync(restaurantId, r.Name, id, ct);
            Apply(r, item);   // open orders keep the price they were ordered at
            await _db.SaveChangesAsync(ct);
            return ToResponse(item);
        }

        public async Task<MenuItemResponseDto?> SetAvailabilityAsync(int restaurantId, int id, bool isAvailable, CancellationToken ct = default)
        {
            var item = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurantId, ct);
            if (item is null) return null;
            item.IsAvailable = isAvailable;
            await _db.SaveChangesAsync(ct);
            return ToResponse(item);
        }

        public async Task<bool> DeleteMenuItemAsync(int restaurantId, int id, CancellationToken ct = default)
        {
            var item = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurantId, ct);
            if (item is null) return false;
            if (await _db.RestaurantOrders.AnyAsync(o => o.Items.Any(i => i.MenuItemId == id), ct))
                throw new InvalidOperationException($"'{item.Name}' has been ordered before and can't be deleted. Mark it unavailable instead.");
            _db.MenuItems.Remove(item);
            await _db.SaveChangesAsync(ct);
            return true;
        }

        private async Task EnsureUniqueNameAsync(int restaurantId, string name, int? id, CancellationToken ct)
        {
            var n = name.Trim();
            if (await _db.MenuItems.AnyAsync(m => m.RestaurantId == restaurantId && m.Name == n && m.Id != id, ct))
                throw new InvalidOperationException($"'{n}' is already on this restaurant's menu.");
        }

        private static void Apply(MenuItemRequestDto r, MenuItemModel m)
        {
            m.Name = r.Name.Trim();
            m.Category = r.Category.Trim();
            m.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
            m.Price = Math.Round(r.Price ?? 0, 2);
            m.IsVeg = r.IsVeg;
            m.IsAvailable = r.IsAvailable;
            m.DisplayOrder = r.DisplayOrder;
        }

        private MenuItemResponseDto ToResponse(MenuItemModel m) => new()
        {
            Id = m.Id,
            RestaurantId = m.RestaurantId,
            Name = m.Name,
            Category = m.Category,
            Description = m.Description,
            Price = m.Price,
            GstRatePercent = GstRate,
            PriceWithGst = Money(m.Price * (1 + GstRate / 100)),
            IsVeg = m.IsVeg,
            IsAvailable = m.IsAvailable,
            DisplayOrder = m.DisplayOrder
        };

        // =====================================================================
        // Tables
        // =====================================================================

        public async Task<List<TableResponseDto>?> GetTablesAsync(int restaurantId, CancellationToken ct = default)
        {
            if (await RestaurantAsync(restaurantId, ct) is null) return null;

            var tables = await _db.RestaurantTables.AsNoTracking().Where(t => t.RestaurantId == restaurantId).ToListAsync(ct);
            var open = await OpenOrderByTableAsync(restaurantId, ct);
            return tables.OrderBy(t => t.TableNumber.Length).ThenBy(t => t.TableNumber)
                         .Select(t => ToResponse(t, open.GetValueOrDefault(t.Id))).ToList();
        }

        public async Task<TableResponseDto?> CreateTableAsync(int restaurantId, TableRequestDto r, CancellationToken ct = default)
        {
            if (await RestaurantAsync(restaurantId, ct) is null) return null;
            await EnsureUniqueTableAsync(restaurantId, r.TableNumber, null, ct);

            var t = new RestaurantTableModel { RestaurantId = restaurantId, TableNumber = r.TableNumber.Trim(), Seats = r.Seats, IsActive = r.IsActive };
            _db.RestaurantTables.Add(t);
            await _db.SaveChangesAsync(ct);
            return ToResponse(t, null);
        }

        public async Task<TableResponseDto?> UpdateTableAsync(int restaurantId, int id, TableRequestDto r, CancellationToken ct = default)
        {
            var t = await _db.RestaurantTables.FirstOrDefaultAsync(x => x.Id == id && x.RestaurantId == restaurantId, ct);
            if (t is null) return null;
            await EnsureUniqueTableAsync(restaurantId, r.TableNumber, id, ct);

            var openOrder = (await OpenOrderByTableAsync(restaurantId, ct)).GetValueOrDefault(id);
            if (!r.IsActive && openOrder is not null)
                throw new InvalidOperationException($"Table {t.TableNumber} has an open order (#{openOrder}); settle it before deactivating the table.");

            t.TableNumber = r.TableNumber.Trim();
            t.Seats = r.Seats;
            t.IsActive = r.IsActive;
            await _db.SaveChangesAsync(ct);
            return ToResponse(t, openOrder);
        }

        public async Task<bool> DeleteTableAsync(int restaurantId, int id, CancellationToken ct = default)
        {
            var t = await _db.RestaurantTables.FirstOrDefaultAsync(x => x.Id == id && x.RestaurantId == restaurantId, ct);
            if (t is null) return false;
            if (await _db.RestaurantOrders.AnyAsync(o => o.TableId == id, ct))
                throw new InvalidOperationException($"Table {t.TableNumber} has order history and can't be deleted. Set IsActive to false instead.");
            _db.RestaurantTables.Remove(t);
            await _db.SaveChangesAsync(ct);
            return true;
        }

        private async Task EnsureUniqueTableAsync(int restaurantId, string number, int? id, CancellationToken ct)
        {
            var n = number.Trim();
            if (await _db.RestaurantTables.AnyAsync(t => t.RestaurantId == restaurantId && t.TableNumber == n && t.Id != id, ct))
                throw new InvalidOperationException($"Table {n} already exists in this restaurant.");
        }

        // tableId -> open order id
        private async Task<Dictionary<int, int?>> OpenOrderByTableAsync(int restaurantId, CancellationToken ct) =>
            (await _db.RestaurantOrders.AsNoTracking()
                .Where(o => o.RestaurantId == restaurantId && o.Status == OrderStatus.Open && o.TableId != null)
                .Select(o => new { TableId = o.TableId!.Value, o.Id }).ToListAsync(ct))
            .GroupBy(x => x.TableId).ToDictionary(g => g.Key, g => (int?)g.First().Id);

        private static TableResponseDto ToResponse(RestaurantTableModel t, int? openOrderId) => new()
        {
            Id = t.Id, RestaurantId = t.RestaurantId, TableNumber = t.TableNumber, Seats = t.Seats, IsActive = t.IsActive, OpenOrderId = openOrderId
        };

        // =====================================================================
        // Orders
        // =====================================================================

        private IQueryable<RestaurantOrderModel> Orders =>
            _db.RestaurantOrders.Include(o => o.Restaurant).Include(o => o.Table).Include(o => o.Items);

        public async Task<OrderResponseDto> CreateOrderAsync(CreateOrderDto r, int? userId, CancellationToken ct = default)
        {
            var restaurant = await RestaurantAsync(r.RestaurantId ?? 0, ct) ?? throw new ArgumentException($"Restaurant {r.RestaurantId} does not exist.");
            EnsureOpen(restaurant);

            // Serializable: two waiters can't seat different orders at the same free table
            await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);

            var order = new RestaurantOrderModel
            {
                RestaurantId = restaurant.Id,
                Type = r.Type,
                GuestName = Clean(r.GuestName),
                Covers = r.Covers,
                Notes = Clean(r.Notes),
                CreatedByUserId = userId
            };

            switch (r.Type)
            {
                case OrderType.DineIn:
                    var tableId = r.TableId ?? throw new ArgumentException("A dine-in order needs a TableId.");
                    var table = await _db.RestaurantTables.FirstOrDefaultAsync(t => t.Id == tableId && t.RestaurantId == restaurant.Id, ct)
                                ?? throw new ArgumentException($"Table {tableId} doesn't belong to {restaurant.RoomNumber}.");
                    if (!table.IsActive) throw new ArgumentException($"Table {table.TableNumber} is not in use.");
                    var busy = await _db.RestaurantOrders.Where(o => o.TableId == tableId && o.Status == OrderStatus.Open).Select(o => (int?)o.Id).FirstOrDefaultAsync(ct);
                    if (busy is not null)
                        throw new InvalidOperationException($"Table {table.TableNumber} is occupied (order #{busy}). Add items to that order instead.");
                    order.TableId = tableId;
                    if (r.BookingId is not null) order.BookingId = (await CheckedInBookingAsync(r.BookingId.Value, ct)).Id;
                    break;

                case OrderType.RoomService:
                    if (!restaurant.RoomServiceAvailable) throw new InvalidOperationException($"{restaurant.RoomNumber} doesn't do room service.");
                    if (r.TableId is not null) throw new ArgumentException("A room-service order has no table.");
                    order.BookingId = (await CheckedInBookingAsync(r.BookingId ?? throw new ArgumentException("A room-service order needs the guest's BookingId."), ct)).Id;
                    break;

                case OrderType.Takeaway:
                    if (r.TableId is not null) throw new ArgumentException("A takeaway order has no table.");
                    if (r.BookingId is not null) order.BookingId = (await CheckedInBookingAsync(r.BookingId.Value, ct)).Id;
                    break;
            }

            await AddItemsToAsync(order, r.Items, ct);
            _db.RestaurantOrders.Add(order);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation($"Restaurant order {order.Id} ({order.Type}) opened at {restaurant.RoomNumber}: {order.Items.Count} item(s)");
            return (await GetOrderAsync(order.Id, null, ct))!;
        }

        public async Task<OrderResponseDto?> CreateGuestRoomServiceOrderAsync(int customerId, GuestRoomServiceOrderDto r, int? userId, CancellationToken ct = default)
        {
            // The guest's current stay (most recent check-in)
            var bookingId = await _db.Bookings.Where(b => b.CustomerId == customerId && b.Status == BookingStatus.CheckedIn)
                                    .OrderByDescending(b => b.CheckedInAt).Select(b => (int?)b.Id).FirstOrDefaultAsync(ct);
            if (bookingId is null)
                throw new InvalidOperationException("Room service is available to guests who are checked in.");

            var order = await CreateOrderAsync(new CreateOrderDto
            {
                RestaurantId = r.RestaurantId,
                Type = OrderType.RoomService,
                BookingId = bookingId,
                Notes = r.Notes,
                Items = r.Items
            }, userId, ct);

            // Let the restaurant team know a guest ordered from their room
            await _notify.NotifyRoleAsync("Restaurant", "RoomServiceOrder",
                new Modules.Notification_Objects.DTOs.NotificationMessage(
                    $"New room-service order #{order.Id}",
                    $"Order #{order.Id} for booking #{bookingId}: " + string.Join(", ", order.Items.Select(i => $"{i.Quantity} x {i.Name}"))),
                "RestaurantOrder", order.Id, ct);

            return order;
        }

        public async Task<List<OrderResponseDto>> GetOrdersAsync(OrderQuery q, CancellationToken ct = default)
        {
            var query = Orders.AsNoTracking();
            if (q.RestaurantId is not null) query = query.Where(o => o.RestaurantId == q.RestaurantId);
            if (q.Status is not null) query = query.Where(o => o.Status == q.Status);
            if (q.Type is not null) query = query.Where(o => o.Type == q.Type);
            if (q.BookingId is not null) query = query.Where(o => o.BookingId == q.BookingId);
            if (q.Date is DateOnly day)
            {
                var (fromUtc, toUtc) = UtcRange(day, day);
                query = query.Where(o => o.CreatedOn >= fromUtc && o.CreatedOn < toUtc);
            }

            var orders = await query.OrderByDescending(o => o.Id).Take(500).ToListAsync(ct);
            var invoiceNumbers = await InvoiceNumbersAsync(orders, ct);
            return orders.Select(o => ToResponse(o, invoiceNumbers)).ToList();
        }

        public async Task<OrderResponseDto?> GetOrderAsync(int id, int? customerId = null, CancellationToken ct = default)
        {
            var order = await Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, ct);
            if (order is null) return null;
            if (customerId is not null &&
                !await _db.Bookings.AnyAsync(b => b.Id == order.BookingId && b.CustomerId == customerId, ct))
                return null;
            return ToResponse(order, await InvoiceNumbersAsync(new[] { order }, ct));
        }

        public async Task<OrderResponseDto?> AddItemsAsync(int orderId, AddItemsDto r, CancellationToken ct = default)
        {
            var order = await Orders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
            if (order is null) return null;
            RequireOpen(order);

            await AddItemsToAsync(order, r.Items, ct);
            await _db.SaveChangesAsync(ct);
            return await GetOrderAsync(orderId, null, ct);
        }

        public async Task<OrderResponseDto?> CancelItemAsync(int orderId, int itemId, CancellationToken ct = default)
        {
            var order = await Orders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
            var item = order?.Items.FirstOrDefault(i => i.Id == itemId);
            if (order is null || item is null) return null;
            RequireOpen(order);
            if (item.Status is not (KitchenStatus.Pending or KitchenStatus.Preparing))
                throw new InvalidOperationException($"'{item.Name}' is already {item.Status} and can't be cancelled.");

            item.Status = KitchenStatus.Cancelled;
            item.StatusChangedOn = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return await GetOrderAsync(orderId, null, ct);
        }

        // Kitchen flow: Pending -> Preparing -> Ready -> Served (steps can be skipped forward, never back)
        public async Task<OrderResponseDto?> SetItemStatusAsync(int orderId, int itemId, KitchenStatus status, CancellationToken ct = default)
        {
            var order = await Orders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
            var item = order?.Items.FirstOrDefault(i => i.Id == itemId);
            if (order is null || item is null) return null;
            RequireOpen(order);

            if (status == KitchenStatus.Cancelled)
                throw new ArgumentException("Use DELETE api/restaurant-orders/{id}/items/{itemId} to cancel an item.");
            if (item.Status == KitchenStatus.Cancelled)
                throw new InvalidOperationException($"'{item.Name}' was cancelled.");
            if (status <= item.Status)
                throw new InvalidOperationException($"'{item.Name}' is already {item.Status}; it can only move forward (Pending, Preparing, Ready, Served).");

            item.Status = status;
            item.StatusChangedOn = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return await GetOrderAsync(orderId, null, ct);
        }

        public async Task<OrderResponseDto?> SettleAsync(int orderId, SettleOrderDto r, int? userId, CancellationToken ct = default)
        {
            var type = _charges.Find(ChargeTypeCode)
                       ?? throw new InvalidOperationException($"The '{ChargeTypeCode}' charge type is missing from appsettings Charges:Types.");

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            // Lock the order so it can't be settled twice
            var locked = await _db.RestaurantOrders.FromSqlInterpolated($"SELECT * FROM RestaurantOrders WITH (UPDLOCK, ROWLOCK) WHERE Id = {orderId}").FirstOrDefaultAsync(ct);
            if (locked is null) return null;
            var order = await Orders.FirstAsync(o => o.Id == orderId, ct);
            RequireOpen(order);

            var billable = order.Items.Where(i => i.Status != KitchenStatus.Cancelled).ToList();
            if (billable.Count == 0)
                throw new InvalidOperationException("Nothing to bill: every item is cancelled. Cancel the order instead.");
            var notServed = billable.Where(i => i.Status != KitchenStatus.Served).ToList();
            if (notServed.Count > 0)
                throw new InvalidOperationException("Not served yet: " + string.Join(", ", notServed.Select(i => $"{i.Name} ({i.Status})")) + ". Serve or cancel them first.");

            var bill = BuildBill(order, type, Today, userId);
            var lines = bill.Lines;
            order.FoodAmount = bill.Food;
            order.DiscountAmount = bill.Discount;
            order.ServiceChargeAmount = bill.ServiceCharge;

            if (r.Mode == SettleMode.ChargeToRoom)
            {
                var bookingId = order.BookingId ?? throw new InvalidOperationException("This order isn't linked to a hotel stay. Use PayNow.");
                var booking = await _db.Bookings.FromSqlInterpolated($"SELECT * FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE Id = {bookingId}").FirstAsync(ct);
                if (booking.Status != BookingStatus.CheckedIn)
                    throw new InvalidOperationException($"The guest's booking is {booking.Status}; only checked-in stays can be charged. Use PayNow.");

                foreach (var line in lines) line.BookingId = bookingId;
                _db.Charges.AddRange(lines);
                booking.ChargesAmount += lines.Sum(l => l.TotalAmount);
                order.Settlement = OrderSettlement.ChargedToRoom;
            }
            else
            {
                if (r.PaymentMethod is not PaymentMethod method)
                    throw new ArgumentException("PaymentMethod is required to pay now.");

                _db.Charges.AddRange(lines);   // no booking: walk-in bill
                await _db.SaveChangesAsync(ct);

                var party = await PartyForAsync(order, r, ct);
                var invoice = await _invoices.IssueWalkInChargeInvoiceAsync(party, lines, $"restaurant order {order.Id}", ct);

                order.Settlement = OrderSettlement.PaidNow;
                order.PaymentMethod = method.ToString();
                order.PaymentReference = Clean(r.PaymentReference);
                order.InvoiceId = invoice.Id;
            }

            order.TaxableAmount = lines.Sum(l => l.TaxableAmount);
            order.CgstAmount = lines.Sum(l => l.CgstAmount);
            order.SgstAmount = lines.Sum(l => l.SgstAmount);
            order.TotalAmount = lines.Sum(l => l.TotalAmount);
            order.Status = OrderStatus.Settled;
            order.SettledOn = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation($"Restaurant order {orderId} settled ({order.Settlement}): {order.TotalAmount:0.00}");
            return await GetOrderAsync(orderId, null, ct);
        }

        public async Task<OrderResponseDto?> SetDiscountAsync(int orderId, SetOrderDiscountDto r, CancellationToken ct = default)
        {
            var order = await Orders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
            if (order is null) return null;
            RequireOpen(order);

            var value = r.Type == DiscountType.None ? 0 : r.Value ?? throw new ArgumentException("Value is required.");
            if (decimal.Round(value, 2) != value)
                throw new ArgumentException("Discount can have at most 2 decimal places.");
            if (r.Type == DiscountType.Percent && (value <= 0 || value > _settings.MaxDiscountPercent))
                throw new ArgumentException($"A percent discount must be more than 0 and at most {_settings.MaxDiscountPercent:0.##}%.");
            if (r.Type == DiscountType.Amount && value <= 0)
                throw new ArgumentException("A discount amount must be more than 0.");
            if (r.Type != DiscountType.None && string.IsNullOrWhiteSpace(r.Reason))
                throw new ArgumentException("Give a reason for the discount.");

            order.DiscountType = r.Type;
            order.DiscountValue = value;
            order.DiscountReason = r.Type == DiscountType.None ? null : r.Reason!.Trim();
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation($"Restaurant order {orderId}: discount {r.Type} {value} ({order.DiscountReason})");
            return await GetOrderAsync(orderId, null, ct);
        }

        // Service charge is voluntary: recorded only after the guest agrees, and can be removed at any time before settling
        public async Task<OrderResponseDto?> SetServiceChargeAsync(int orderId, bool accepted, CancellationToken ct = default)
        {
            var order = await Orders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
            if (order is null) return null;
            RequireOpen(order);
            if (accepted && _settings.ServiceChargePercent <= 0)
                throw new InvalidOperationException("Service charge isn't offered (Restaurant:ServiceChargePercent is 0).");

            order.ServiceChargeAccepted = accepted;
            order.ServiceChargePercent = accepted ? _settings.ServiceChargePercent : 0;
            await _db.SaveChangesAsync(ct);
            return await GetOrderAsync(orderId, null, ct);
        }

        public async Task<OrderResponseDto?> CancelOrderAsync(int orderId, string reason, CancellationToken ct = default)
        {
            var order = await Orders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
            if (order is null) return null;
            RequireOpen(order);
            if (order.Items.Any(i => i.Status is KitchenStatus.Ready or KitchenStatus.Served))
                throw new InvalidOperationException("Some food is already ready or served; settle the order (cancel the other items) instead.");

            foreach (var i in order.Items.Where(i => i.Status != KitchenStatus.Cancelled))
            {
                i.Status = KitchenStatus.Cancelled;
                i.StatusChangedOn = DateTime.UtcNow;
            }
            order.Status = OrderStatus.Cancelled;
            order.CancelReason = reason.Trim();
            order.SettledOn = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return await GetOrderAsync(orderId, null, ct);
        }

        // =====================================================================
        // Kitchen board and sales
        // =====================================================================

        public async Task<List<KitchenTicketDto>?> GetKitchenAsync(int restaurantId, CancellationToken ct = default)
        {
            if (await RestaurantAsync(restaurantId, ct) is null) return null;

            var orders = await Orders.AsNoTracking()
                .Where(o => o.RestaurantId == restaurantId && o.Status == OrderStatus.Open)
                .ToListAsync(ct);

            var bookingIds = orders.Where(o => o.BookingId != null).Select(o => o.BookingId!.Value).Distinct().ToList();
            var rooms = await _db.Bookings.AsNoTracking().Where(b => bookingIds.Contains(b.Id))
                                 .Select(b => new { b.Id, b.Room.RoomNumber }).ToDictionaryAsync(x => x.Id, x => x.RoomNumber, ct);
            var now = DateTime.UtcNow;

            return orders
                .Select(o => new { Order = o, Items = o.Items.Where(i => i.Status is KitchenStatus.Pending or KitchenStatus.Preparing or KitchenStatus.Ready).ToList() })
                .Where(x => x.Items.Count > 0)
                .Select(x =>
                {
                    var oldest = x.Items.Min(i => i.OrderedOn);
                    return new KitchenTicketDto
                    {
                        OrderId = x.Order.Id,
                        Type = x.Order.Type.ToString(),
                        TableNumber = x.Order.Table?.TableNumber,
                        BookingId = x.Order.BookingId,
                        RoomNumber = x.Order.BookingId is int b ? rooms.GetValueOrDefault(b) : null,
                        GuestName = x.Order.GuestName,
                        OldestItemOrderedOn = oldest,
                        WaitingMinutes = (int)(now - oldest).TotalMinutes,
                        Items = x.Items.OrderBy(i => i.OrderedOn).Select(ToResponse).ToList()
                    };
                })
                .OrderBy(t => t.OldestItemOrderedOn)   // longest-waiting first
                .ToList();
        }

        public async Task<SalesReportDto?> GetSalesAsync(int restaurantId, DateOnly from, DateOnly to, CancellationToken ct = default)
        {
            var restaurant = await RestaurantAsync(restaurantId, ct);
            if (restaurant is null) return null;
            if (to < from) throw new ArgumentException("To must be on or after From.");

            var (fromUtc, toUtc) = UtcRange(from, to);
            var orders = await _db.RestaurantOrders.AsNoTracking().Include(o => o.Items)
                .Where(o => o.RestaurantId == restaurantId && o.SettledOn >= fromUtc && o.SettledOn < toUtc
                            && (o.Status == OrderStatus.Settled || o.Status == OrderStatus.Cancelled))
                .ToListAsync(ct);
            var settled = orders.Where(o => o.Status == OrderStatus.Settled).ToList();

            return new SalesReportDto
            {
                RestaurantId = restaurantId,
                RestaurantName = restaurant.RoomNumber,
                From = from,
                To = to,
                SettledOrders = settled.Count,
                CancelledOrders = orders.Count - settled.Count,
                Covers = settled.Sum(o => o.Covers ?? 0),
                FoodAmount = settled.Sum(o => o.FoodAmount),
                DiscountAmount = settled.Sum(o => o.DiscountAmount),
                DiscountedOrders = settled.Count(o => o.DiscountAmount > 0),
                ServiceChargeAmount = settled.Sum(o => o.ServiceChargeAmount),
                OrdersWithServiceCharge = settled.Count(o => o.ServiceChargeAmount > 0),
                TaxableAmount = settled.Sum(o => o.TaxableAmount),
                CgstAmount = settled.Sum(o => o.CgstAmount),
                SgstAmount = settled.Sum(o => o.SgstAmount),
                TotalAmount = settled.Sum(o => o.TotalAmount),
                AverageOrderValue = settled.Count == 0 ? 0 : Money(settled.Sum(o => o.TotalAmount) / settled.Count),
                TotalByOrderType = settled.GroupBy(o => o.Type.ToString()).ToDictionary(g => g.Key, g => g.Sum(o => o.TotalAmount)),
                TotalBySettlement = settled.GroupBy(o => o.Settlement.ToString()).ToDictionary(g => g.Key, g => g.Sum(o => o.TotalAmount)),
                PaidNowByMethod = settled.Where(o => o.Settlement == OrderSettlement.PaidNow)
                                         .GroupBy(o => o.PaymentMethod ?? "?").ToDictionary(g => g.Key, g => g.Sum(o => o.TotalAmount)),
                TopItems = settled.SelectMany(o => o.Items).Where(i => i.Status == KitchenStatus.Served)
                    .GroupBy(i => i.Name)
                    .Select(g => new TopItemDto { Name = g.Key, Quantity = g.Sum(i => i.Quantity), Amount = g.Sum(i => i.UnitPrice * i.Quantity) })
                    .OrderByDescending(t => t.Quantity).ThenByDescending(t => t.Amount).Take(10).ToList()
            };
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private void EnsureOpen(RestaurantModel restaurant)
        {
            if (!restaurant.IsActive)
                throw new InvalidOperationException($"{restaurant.RoomNumber} is not in use.");
            var now = TimeOnly.FromDateTime(LocalNow.DateTime);
            if (!restaurant.IsOpenAt(now))
                throw new InvalidOperationException($"{restaurant.RoomNumber} is closed now (open {restaurant.OpensAt:HH\\:mm} to {restaurant.ClosesAt:HH\\:mm}).");
        }

        private async Task<BookingModel> CheckedInBookingAsync(int bookingId, CancellationToken ct)
        {
            var booking = await _db.Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bookingId, ct)
                          ?? throw new ArgumentException($"Booking {bookingId} does not exist.");
            if (booking.Status != BookingStatus.CheckedIn)
                throw new InvalidOperationException($"Booking {bookingId} is {booking.Status}; only checked-in guests can order to their room.");
            return booking;
        }

        private async Task AddItemsToAsync(RestaurantOrderModel order, List<OrderItemRequestDto> items, CancellationToken ct)
        {
            if (items.Count == 0) throw new ArgumentException("Add at least one item.");

            var ids = items.Select(i => i.MenuItemId ?? 0).Distinct().ToList();
            var menu = await _db.MenuItems.Where(m => ids.Contains(m.Id) && m.RestaurantId == order.RestaurantId).ToDictionaryAsync(m => m.Id, ct);

            foreach (var i in items)
            {
                if (!menu.TryGetValue(i.MenuItemId ?? 0, out var m))
                    throw new ArgumentException($"Menu item {i.MenuItemId} isn't on this restaurant's menu.");
                if (!m.IsAvailable)
                    throw new InvalidOperationException($"'{m.Name}' is not available right now.");

                order.Items.Add(new RestaurantOrderItemModel
                {
                    MenuItemId = m.Id,
                    Name = m.Name,
                    UnitPrice = m.Price,
                    IsVeg = m.IsVeg,
                    Quantity = i.Quantity,
                    Notes = Clean(i.Notes)
                });
            }
        }

        // Bill-to on a pay-now invoice: the hotel guest (if linked), a business (GSTIN), or a walk-in
        private async Task<InvoiceParty> PartyForAsync(RestaurantOrderModel order, SettleOrderDto r, CancellationToken ct)
        {
            if (!string.IsNullOrWhiteSpace(r.BillToGstin))
                return new InvoiceParty(null, null, Clean(r.BillToName) ?? Clean(r.CompanyName) ?? "Business guest",
                                        Clean(r.CompanyName), null, Clean(r.BillToPhone), r.BillToGstin.Trim());

            if (order.BookingId is int bookingId)
            {
                var c = await _db.Bookings.AsNoTracking().Where(b => b.Id == bookingId).Select(b => b.Customer).FirstAsync(ct);
                return new InvoiceParty(null, c.Id, c.Name, c.CompanyName, c.Address, c.PhoneNumber, c.Gstin);
            }

            return new InvoiceParty(null, null, Clean(r.BillToName) ?? order.GuestName ?? "Walk-in guest", null, null, Clean(r.BillToPhone), null);
        }

        private static void RequireOpen(RestaurantOrderModel order)
        {
            if (order.Status != OrderStatus.Open)
                throw new InvalidOperationException($"Order #{order.Id} is {order.Status}.");
        }

        private async Task<Dictionary<int, string>> InvoiceNumbersAsync(IEnumerable<RestaurantOrderModel> orders, CancellationToken ct)
        {
            var ids = orders.Where(o => o.InvoiceId != null).Select(o => o.InvoiceId!.Value).ToList();
            return ids.Count == 0 ? new()
                : await _db.Invoices.AsNoTracking().Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.InvoiceNumber, ct);
        }

        // The bill as charge lines: one per item, then "Less: discount" (negative) and "Service charge" lines.
        // Discount comes off the food value; service charge is on the food after discount; GST applies to all of it.
        // Used both for the preview of an open order and for settling, so the two always match.
        private (List<ChargeModel> Lines, decimal Food, decimal Discount, decimal ServiceCharge) BuildBill(
            RestaurantOrderModel order, ChargeType type, DateOnly date, int? userId)
        {
            var venue = order.Restaurant?.RoomNumber ?? "Restaurant";
            var billable = order.Items.Where(i => i.Status != KitchenStatus.Cancelled).OrderBy(i => i.Id).ToList();

            var lines = billable.Select(i => ChargeService.NewCharge(type, $"{venue}: {i.Name}", i.Quantity, i.UnitPrice, date, userId)).ToList();
            var food = lines.Sum(l => l.TaxableAmount);

            var discount = order.DiscountType switch
            {
                DiscountType.Percent => Money(food * order.DiscountValue / 100),
                DiscountType.Amount => Math.Min(Money(order.DiscountValue), food),
                _ => 0m
            };
            if (discount > 0)
            {
                var label = order.DiscountType == DiscountType.Percent ? $"{order.DiscountValue:0.##}% " : "";
                lines.Add(ChargeService.NewCharge(type, $"{venue}: Less discount {label}- {order.DiscountReason}", 1, -discount, date, userId));
            }

            var service = order.ServiceChargeAccepted ? Money((food - discount) * order.ServiceChargePercent / 100) : 0m;
            if (service > 0)
                lines.Add(ChargeService.NewCharge(type, $"{venue}: Service charge {order.ServiceChargePercent:0.##}% (voluntary)", 1, service, date, userId));

            foreach (var l in lines) l.RestaurantOrderId = order.Id;
            return (lines, food, discount, service);
        }

        private OrderResponseDto ToResponse(RestaurantOrderModel o, Dictionary<int, string> invoiceNumbers)
        {
            // Open order: preview the bill exactly as settling would. Settled: the stored amounts.
            decimal subtotal, discount, service, taxable, gst;
            var type = _charges.Find(ChargeTypeCode);
            if (o.Status == OrderStatus.Settled)
                (subtotal, discount, service, taxable, gst) = (o.FoodAmount, o.DiscountAmount, o.ServiceChargeAmount, o.TaxableAmount, o.CgstAmount + o.SgstAmount);
            else if (type is not null && o.Status == OrderStatus.Open)
            {
                var bill = BuildBill(o, type, Today, null);
                (subtotal, discount, service) = (bill.Food, bill.Discount, bill.ServiceCharge);
                taxable = bill.Lines.Sum(l => l.TaxableAmount);
                gst = bill.Lines.Sum(l => l.CgstAmount + l.SgstAmount);
            }
            else
                (subtotal, discount, service, taxable, gst) = (0, 0, 0, 0, 0);

            return new OrderResponseDto
            {
                Id = o.Id,
                RestaurantId = o.RestaurantId,
                RestaurantName = o.Restaurant?.RoomNumber ?? string.Empty,
                Type = o.Type.ToString(),
                Status = o.Status.ToString(),
                TableId = o.TableId,
                TableNumber = o.Table?.TableNumber,
                BookingId = o.BookingId,
                GuestName = o.GuestName,
                Covers = o.Covers,
                Notes = o.Notes,
                Items = o.Items.OrderBy(i => i.Id).Select(ToResponse).ToList(),
                DiscountType = o.DiscountType.ToString(),
                DiscountValue = o.DiscountValue,
                DiscountReason = o.DiscountReason,
                ServiceChargeAccepted = o.ServiceChargeAccepted,
                ServiceChargePercent = o.ServiceChargePercent,
                Subtotal = subtotal,
                EstimatedDiscount = discount,
                EstimatedServiceCharge = service,
                EstimatedTaxable = taxable,
                GstRatePercent = GstRate,
                EstimatedGst = gst,
                EstimatedTotal = taxable + gst,
                Settlement = o.Settlement.ToString(),
                FoodAmount = o.FoodAmount,
                DiscountAmount = o.DiscountAmount,
                ServiceChargeAmount = o.ServiceChargeAmount,
                TaxableAmount = o.TaxableAmount,
                CgstAmount = o.CgstAmount,
                SgstAmount = o.SgstAmount,
                TotalAmount = o.TotalAmount,
                PaymentMethod = o.PaymentMethod,
                PaymentReference = o.PaymentReference,
                InvoiceId = o.InvoiceId,
                InvoiceNumber = o.InvoiceId is int id ? invoiceNumbers.GetValueOrDefault(id) : null,
                CancelReason = o.CancelReason,
                CreatedOn = o.CreatedOn,
                SettledOn = o.SettledOn
            };
        }

        private static OrderItemResponseDto ToResponse(RestaurantOrderItemModel i) => new()
        {
            Id = i.Id,
            MenuItemId = i.MenuItemId,
            Name = i.Name,
            IsVeg = i.IsVeg,
            UnitPrice = i.UnitPrice,
            Quantity = i.Quantity,
            Amount = i.Amount,
            Notes = i.Notes,
            Status = i.Status.ToString(),
            OrderedOn = i.OrderedOn,
            StatusChangedOn = i.StatusChangedOn
        };

        // Local days -> UTC range [from 00:00, to+1 00:00)
        private (DateTime FromUtc, DateTime ToUtc) UtcRange(DateOnly from, DateOnly to) =>
            (TimeZoneInfo.ConvertTimeToUtc(from.ToDateTime(TimeOnly.MinValue), _time.LocalTimeZone),
             TimeZoneInfo.ConvertTimeToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue), _time.LocalTimeZone));

        private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    }
}
