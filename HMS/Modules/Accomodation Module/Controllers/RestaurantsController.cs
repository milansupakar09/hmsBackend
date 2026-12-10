using HMS.Models.Business_Objects.Accomodation_Module.DTOs;
using HMS.Services;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    // The restaurant venues themselves. Menu, tables, orders and kitchen are in the Restaurant Module.
    [Route("api/restaurants")]
    public class RestaurantsController : RoomTypeControllerBase<RestaurantRequestDto, RestaurantResponseDto>
    {
        public RestaurantsController(IRestaurantService service) : base(service) { }
    }
}
