using HMS.Models.Business_Objects.Accomodation_Module.DTOs;
using HMS.Services;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    [Route("api/bedrooms")]
    public class BedRoomsController : RoomTypeControllerBase<BedRoomRequestDto, BedRoomResponseDto>
    {
        public BedRoomsController(IBedRoomService service) : base(service) { }
    }
}
