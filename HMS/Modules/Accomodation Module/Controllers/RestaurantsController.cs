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
        // Read-only venue list for anyone signed in: restaurant staff (POS, kitchen, menu), who don't
        // have Rooms.View, and checked-in guests choosing where to order room service from.
        // Names, hours and room-service flag only matter here; editing still needs Rooms.* permissions.
        [HttpGet("venues")]
        public async Task<ActionResult<List<RestaurantResponseDto>>> Venues(CancellationToken ct) =>
            Ok(await _service.GetAllAsync(ct));
    }
}
