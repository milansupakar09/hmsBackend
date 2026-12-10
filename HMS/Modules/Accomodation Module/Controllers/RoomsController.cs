using HMS.Models.Business_Objects.Accomodation_Module.DTOs;
using HMS.Services;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    // Rooms without a special kind: offices and restaurants.
    // Bedrooms and halls have their own controllers.
    [Route("api/rooms")]
    public class RoomsController : RoomTypeControllerBase<RoomRequestDto, RoomResponseDto>
    {
        public RoomsController(IRoomService service) : base(service) { }
    }
}
