using HMS.Models.Business_Objects.Accomodation_Module.DTOs;
using HMS.Services;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    [Route("api/party-halls")]
    public class PartyHallsController : RoomTypeControllerBase<PartyHallRequestDto, PartyHallResponseDto>
    {
        public PartyHallsController(IPartyHallService service) : base(service) { }
    }
}
