using HMS.Models.Business_Objects.Accomodation_Module.DTOs;
using HMS.Services;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    [Route("api/meeting-halls")]
    public class MeetingHallsController : RoomTypeControllerBase<MeetingHallRequestDto, MeetingHallResponseDto>
    {
        public MeetingHallsController(IMeetingHallService service) : base(service) { }
    }
}
