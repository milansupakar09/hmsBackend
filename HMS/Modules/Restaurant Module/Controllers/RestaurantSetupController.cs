using HMS.Modules.Restaurant_Module.DTOs;
using HMS.Modules.Security_Objects;
using HMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    // Menu, tables, kitchen board and sales of one restaurant: api/restaurants/{restaurantId}/...
    // (The restaurant venues themselves are CRUD'ed at api/restaurants, in the Accomodation Module.)
    [ApiController]
    [Route("api/restaurants/{restaurantId:int}")]
    [Authorize]
    public class RestaurantSetupController : ControllerBase
    {
        private readonly IRestaurantOperationsService _ops;

        public RestaurantSetupController(IRestaurantOperationsService ops)
        {
            _ops = ops;
        }

        // ---------- Menu ----------

        // GET api/restaurants/5/menu?category=Starters&vegOnly=true&availableOnly=true&search=paneer
        // Any signed-in user, including guests browsing for room service
        [HttpGet("menu")]
        public async Task<ActionResult<List<MenuItemResponseDto>>> GetMenu(int restaurantId, [FromQuery] MenuQuery query, CancellationToken ct) =>
            await _ops.GetMenuAsync(restaurantId, query, ct) is { } menu ? Ok(menu) : NotFound();

        [HttpGet("menu/{id:int}")]
        public async Task<ActionResult<MenuItemResponseDto>> GetMenuItem(int restaurantId, int id, CancellationToken ct) =>
            await _ops.GetMenuItemAsync(restaurantId, id, ct) is { } m ? Ok(m) : NotFound();

        [HttpPost("menu")]
        [HasPermission(Permissions.Restaurant.Menu)]
        public Task<ActionResult<MenuItemResponseDto>> CreateMenuItem(int restaurantId, MenuItemRequestDto request, CancellationToken ct) =>
            Run<MenuItemResponseDto>(async () => await _ops.CreateMenuItemAsync(restaurantId, request, ct) is { } m
                ? CreatedAtAction(nameof(GetMenuItem), new { restaurantId, id = m.Id }, m) : NotFound());

        // POST api/restaurants/5/menu/import  -> bulk add/update (the web app sends the rows of a CSV file)
        [HttpPost("menu/import")]
        [HasPermission(Permissions.Restaurant.Menu)]
        public Task<ActionResult<MenuImportResultDto>> ImportMenu(int restaurantId, MenuImportRequestDto request, CancellationToken ct) =>
            Run<MenuImportResultDto>(async () => await _ops.ImportMenuAsync(restaurantId, request, ct) is { } r ? Ok(r) : NotFound());

        [HttpPut("menu/{id:int}")]
        [HasPermission(Permissions.Restaurant.Menu)]
        public Task<ActionResult<MenuItemResponseDto>> UpdateMenuItem(int restaurantId, int id, MenuItemRequestDto request, CancellationToken ct) =>
            Run<MenuItemResponseDto>(async () => await _ops.UpdateMenuItemAsync(restaurantId, id, request, ct) is { } m ? Ok(m) : NotFound());

        // PUT api/restaurants/5/menu/12/availability  { "isAvailable": false }  -> sold out (kitchen can do this)
        [HttpPut("menu/{id:int}/availability")]
        [HasPermission(Permissions.Restaurant.Kitchen)]
        public async Task<ActionResult<MenuItemResponseDto>> SetAvailability(int restaurantId, int id, AvailabilityDto request, CancellationToken ct) =>
            await _ops.SetAvailabilityAsync(restaurantId, id, request.IsAvailable, ct) is { } m ? Ok(m) : NotFound();

        [HttpDelete("menu/{id:int}")]
        [HasPermission(Permissions.Restaurant.Menu)]
        public Task<ActionResult<bool>> DeleteMenuItem(int restaurantId, int id, CancellationToken ct) =>
            Run<bool>(async () => await _ops.DeleteMenuItemAsync(restaurantId, id, ct) ? NoContent() : NotFound());

        // ---------- Tables ----------

        // GET api/restaurants/5/tables  -> with IsOccupied / OpenOrderId for the floor plan
        [HttpGet("tables")]
        [HasPermission(Permissions.Restaurant.Orders)]
        public async Task<ActionResult<List<TableResponseDto>>> GetTables(int restaurantId, CancellationToken ct) =>
            await _ops.GetTablesAsync(restaurantId, ct) is { } t ? Ok(t) : NotFound();

        [HttpPost("tables")]
        [HasPermission(Permissions.Restaurant.Menu)]
        public Task<ActionResult<TableResponseDto>> CreateTable(int restaurantId, TableRequestDto request, CancellationToken ct) =>
            Run<TableResponseDto>(async () => await _ops.CreateTableAsync(restaurantId, request, ct) is { } t ? Created($"api/restaurants/{restaurantId}/tables", t) : NotFound());

        [HttpPut("tables/{id:int}")]
        [HasPermission(Permissions.Restaurant.Menu)]
        public Task<ActionResult<TableResponseDto>> UpdateTable(int restaurantId, int id, TableRequestDto request, CancellationToken ct) =>
            Run<TableResponseDto>(async () => await _ops.UpdateTableAsync(restaurantId, id, request, ct) is { } t ? Ok(t) : NotFound());

        [HttpDelete("tables/{id:int}")]
        [HasPermission(Permissions.Restaurant.Menu)]
        public Task<ActionResult<bool>> DeleteTable(int restaurantId, int id, CancellationToken ct) =>
            Run<bool>(async () => await _ops.DeleteTableAsync(restaurantId, id, ct) ? NoContent() : NotFound());

        // ---------- Kitchen and sales ----------

        // GET api/restaurants/5/kitchen  -> tickets with items to prepare / serve, longest-waiting first
        [HttpGet("kitchen")]
        [HasPermission(Permissions.Restaurant.Kitchen)]
        public async Task<ActionResult<List<KitchenTicketDto>>> Kitchen(int restaurantId, CancellationToken ct) =>
            await _ops.GetKitchenAsync(restaurantId, ct) is { } k ? Ok(k) : NotFound();

        // GET api/restaurants/5/sales?from=2026-12-01&to=2026-12-31
        [HttpGet("sales")]
        [HasPermission(Permissions.Restaurant.Reports)]
        public Task<ActionResult<SalesReportDto>> Sales(int restaurantId, [FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) =>
            Run<SalesReportDto>(async () => await _ops.GetSalesAsync(restaurantId, from, to, ct) is { } s ? Ok(s) : NotFound());

        private async Task<ActionResult<T>> Run<T>(Func<Task<ActionResult<T>>> action)
        {
            try { return await action(); }
            catch (InvalidOperationException ex) { return Conflict(new { Message = ex.Message }); }
            catch (ArgumentException ex) { return BadRequest(new { Message = ex.Message }); }
        }
    }
}
