using HMS.Modules.Restaurant_Module.DTOs;
using HMS.Modules.Security_Objects;
using HMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    // Orders: dine-in, room service, takeaway -> kitchen -> settle (charge to room or pay now)
    [ApiController]
    [Route("api/restaurant-orders")]
    [Authorize]
    public class RestaurantOrdersController : ControllerBase
    {
        private readonly IRestaurantOperationsService _ops;
        private readonly ICustomerService _customers;

        public RestaurantOrdersController(IRestaurantOperationsService ops, ICustomerService customers)
        {
            _ops = ops;
            _customers = customers;
        }

        // ---------- Staff ----------

        // GET api/restaurant-orders?restaurantId=5&status=0&type=1&date=2026-12-04&bookingId=
        [HttpGet]
        [HasPermission(Permissions.Restaurant.Orders)]
        public async Task<ActionResult<List<OrderResponseDto>>> GetAll([FromQuery] OrderQuery query, CancellationToken ct) =>
            Ok(await _ops.GetOrdersAsync(query, ct));

        [HttpGet("{id:int}")]
        [HasPermission(Permissions.Restaurant.Orders)]
        public async Task<ActionResult<OrderResponseDto>> GetById(int id, CancellationToken ct) =>
            await _ops.GetOrderAsync(id, null, ct) is { } o ? Ok(o) : NotFound();

        // POST api/restaurant-orders
        [HttpPost]
        [HasPermission(Permissions.Restaurant.Orders)]
        public Task<ActionResult<OrderResponseDto>> Create(CreateOrderDto request, CancellationToken ct) =>
            Run(async () =>
            {
                var o = await _ops.CreateOrderAsync(request, CurrentUserId(), ct);
                return CreatedAtAction(nameof(GetById), new { id = o.Id }, o);
            });

        // POST api/restaurant-orders/7/items  { "items": [ { "menuItemId": 3, "quantity": 1, "notes": "extra spicy" } ] }
        [HttpPost("{id:int}/items")]
        [HasPermission(Permissions.Restaurant.Orders)]
        public Task<ActionResult<OrderResponseDto>> AddItems(int id, AddItemsDto request, CancellationToken ct) =>
            Run(async () => await _ops.AddItemsAsync(id, request, ct) is { } o ? Ok(o) : NotFound());

        // DELETE api/restaurant-orders/7/items/21  -> cancel an item that isn't ready yet
        [HttpDelete("{id:int}/items/{itemId:int}")]
        [HasPermission(Permissions.Restaurant.Orders)]
        public Task<ActionResult<OrderResponseDto>> CancelItem(int id, int itemId, CancellationToken ct) =>
            Run(async () => await _ops.CancelItemAsync(id, itemId, ct) is { } o ? Ok(o) : NotFound());

        // PUT api/restaurant-orders/7/items/21/status  { "status": 1 }   1 Preparing, 2 Ready, 3 Served
        [HttpPut("{id:int}/items/{itemId:int}/status")]
        [HasPermission(Permissions.Restaurant.Kitchen)]
        public Task<ActionResult<OrderResponseDto>> SetItemStatus(int id, int itemId, ItemStatusDto request, CancellationToken ct) =>
            Run(async () => await _ops.SetItemStatusAsync(id, itemId, request.Status, ct) is { } o ? Ok(o) : NotFound());

        // PUT api/restaurant-orders/7/discount  { "type": 1, "value": 10, "reason": "Regular guest" }   (type 0 removes it)
        [HttpPut("{id:int}/discount")]
        [HasPermission(Permissions.Restaurant.Discount)]
        public Task<ActionResult<OrderResponseDto>> SetDiscount(int id, SetOrderDiscountDto request, CancellationToken ct) =>
            Run(async () => await _ops.SetDiscountAsync(id, request, ct) is { } o ? Ok(o) : NotFound());

        // PUT api/restaurant-orders/7/service-charge  { "accepted": true }
        // Service charge is voluntary (CCPA guidelines): only record it once the guest has agreed to pay it
        [HttpPut("{id:int}/service-charge")]
        [HasPermission(Permissions.Restaurant.Orders)]
        public Task<ActionResult<OrderResponseDto>> SetServiceCharge(int id, ServiceChargeDto request, CancellationToken ct) =>
            Run(async () => await _ops.SetServiceChargeAsync(id, request.Accepted, ct) is { } o ? Ok(o) : NotFound());

        // POST api/restaurant-orders/7/settle  { "mode": 0 }  or  { "mode": 1, "paymentMethod": 0 }
        [HttpPost("{id:int}/settle")]
        [HasPermission(Permissions.Restaurant.Orders)]
        public Task<ActionResult<OrderResponseDto>> Settle(int id, SettleOrderDto request, CancellationToken ct) =>
            Run(async () => await _ops.SettleAsync(id, request, CurrentUserId(), ct) is { } o ? Ok(o) : NotFound());

        // POST api/restaurant-orders/7/cancel  { "reason": "Guest left" }
        [HttpPost("{id:int}/cancel")]
        [HasPermission(Permissions.Restaurant.Orders)]
        public Task<ActionResult<OrderResponseDto>> Cancel(int id, CancelOrderDto request, CancellationToken ct) =>
            Run(async () => await _ops.CancelOrderAsync(id, request.Reason, ct) is { } o ? Ok(o) : NotFound());

        // ---------- Checked-in guest ordering room service from the app ----------

        // POST api/restaurant-orders/my  { "restaurantId": 5, "items": [ { "menuItemId": 1, "quantity": 2 } ] }
        [HttpPost("my")]
        public Task<ActionResult<OrderResponseDto>> CreateMine(GuestRoomServiceOrderDto request, CancellationToken ct) =>
            Run(async () =>
            {
                if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
                var o = await _ops.CreateGuestRoomServiceOrderAsync(customerId, request, CurrentUserId(), ct);
                return o is null ? NotFound() : CreatedAtAction(nameof(GetMine), new { id = o.Id }, o);
            });

        // GET api/restaurant-orders/my/7  -> follow the order's kitchen status
        [HttpGet("my/{id:int}")]
        public async Task<ActionResult<OrderResponseDto>> GetMine(int id, CancellationToken ct)
        {
            if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
            return await _ops.GetOrderAsync(id, customerId, ct) is { } o ? Ok(o) : NotFound();
        }

        // ---------- Helpers ----------

        private int? CurrentUserId() =>
            int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var id) ? id : null;

        private async Task<int?> CurrentCustomerIdAsync(CancellationToken ct) =>
            CurrentUserId() is int userId ? (await _customers.GetByUserIdAsync(userId, ct))?.Id : null;

        private ObjectResult NotCustomer() => NotFound(new { Message = "This login is not linked to a customer." });

        private async Task<ActionResult<OrderResponseDto>> Run(Func<Task<ActionResult<OrderResponseDto>>> action)
        {
            try { return await action(); }
            catch (InvalidOperationException ex) { return Conflict(new { Message = ex.Message }); }
            catch (ArgumentException ex) { return BadRequest(new { Message = ex.Message }); }
        }
    }
}
