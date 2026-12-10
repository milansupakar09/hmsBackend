using HMS.Models.Business_Objects.Accomodation_Module.DTOs;
using HMS.Modules.Security_Objects;
using HMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    // The 5 CRUD endpoints, shared by every room kind.
    // Derived controllers only add a [Route]. Abstract, so MVC doesn't expose it on its own.
    [ApiController]
    [Authorize]
    public abstract class RoomTypeControllerBase<TRequest, TResponse> : ControllerBase
        where TResponse : RoomResponseDto
    {
        private readonly IRoomTypeService<TRequest, TResponse> _service;

        protected RoomTypeControllerBase(IRoomTypeService<TRequest, TResponse> service)
        {
            _service = service;
        }

        // GET api/<kind>
        [HttpGet]
        [HasPermission(Permissions.Rooms.View)]
        public async Task<ActionResult<List<TResponse>>> GetAll(CancellationToken ct) =>
            Ok(await _service.GetAllAsync(ct));

        // GET api/<kind>/5
        [HttpGet("{id:int}")]
        [HasPermission(Permissions.Rooms.View)]
        public async Task<ActionResult<TResponse>> GetById(int id, CancellationToken ct)
        {
            var room = await _service.GetByIdAsync(id, ct);
            return room is null ? NotFound() : Ok(room);
        }

        // POST api/<kind>
        [HttpPost]
        [HasPermission(Permissions.Rooms.Create)]
        public Task<ActionResult<TResponse>> Create(TRequest request, CancellationToken ct) =>
            Run(async () =>
            {
                var room = await _service.CreateAsync(request, ct);
                return CreatedAtAction(nameof(GetById), new { id = room.Id }, room);
            });

        // PUT api/<kind>/5
        [HttpPut("{id:int}")]
        [HasPermission(Permissions.Rooms.Update)]
        public Task<ActionResult<TResponse>> Update(int id, TRequest request, CancellationToken ct) =>
            Run(async () =>
            {
                var room = await _service.UpdateAsync(id, request, ct);
                return room is null ? NotFound() : Ok(room);
            });

        // DELETE api/<kind>/5
        [HttpDelete("{id:int}")]
        [HasPermission(Permissions.Rooms.Delete)]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            try
            {
                return await _service.DeleteAsync(id, ct) ? NoContent() : NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message }); // room has bookings
            }
        }

        // Turns service exceptions into HTTP answers
        private async Task<ActionResult<TResponse>> Run(Func<Task<ActionResult<TResponse>>> action)
        {
            try
            {
                return await action();
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }
    }
}
