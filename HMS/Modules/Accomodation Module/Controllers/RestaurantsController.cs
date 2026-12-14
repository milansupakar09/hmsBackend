using HMS.Models.Business_Objects.Accomodation_Module.DTOs;
using HMS.Modules.Security_Objects;
using HMS.Services;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    // The restaurant venues themselves. Menu, tables, orders and kitchen are in the Restaurant Module.
    [Route("api/restaurants")]
    public class RestaurantsController : RoomTypeControllerBase<RestaurantRequestDto, RestaurantResponseDto>
    {
        private readonly IRestaurantService _service;

        public RestaurantsController(IRestaurantService service) : base(service)
        {
            _service = service;
        }

        // GET api/restaurants/venues
        // Read-only venue list for restaurant staff (POS, kitchen, menu), who don't have Rooms.View.
        [HttpGet("venues")]
        [HasPermission(Permissions.Rooms.View, Permissions.Restaurant.Orders, Permissions.Restaurant.Kitchen,
                       Permissions.Restaurant.Menu, Permissions.Restaurant.Reports)]
        public async Task<ActionResult<List<RestaurantResponseDto>>> Venues(CancellationToken ct) =>
            Ok(await _service.GetAllAsync(ct));
    }
}
