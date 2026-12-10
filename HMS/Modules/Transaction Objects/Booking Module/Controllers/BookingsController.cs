using HMS.Models.AccomodationModule;
using HMS.Modules.Security_Objects;
using HMS.Modules.Transaction_Objects.DTOs;
using HMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    [ApiController]
    [Route("api/bookings")]
    [Authorize]
    public class BookingsController : ControllerBase
    {
        private readonly IBookingService _bookings;
        private readonly ICustomerService _customers;

        public BookingsController(IBookingService bookings, ICustomerService customers)
        {
            _bookings = bookings;
            _customers = customers;
        }

        // ---------- Anyone signed in ----------

        // GET api/bookings/availability?checkIn=2026-12-10&checkOut=2026-12-12&guests=2&category=0
        [HttpGet("availability")]
        public Task<ActionResult<List<AvailableRoomDto>>> Availability(
            [FromQuery] DateOnly checkIn, [FromQuery] DateOnly checkOut,
            [FromQuery] int guests = 1, [FromQuery] RoomCategory? category = null, CancellationToken ct = default) =>
            Run<List<AvailableRoomDto>>(async () => Ok(await _bookings.GetAvailableRoomsAsync(checkIn, checkOut, guests, category, ct)));

        // ---------- Staff ----------

        // GET api/bookings?customerId=&roomId=&status=&from=&to=
        [HttpGet]
        [HasPermission(Permissions.Bookings.View)]
        public async Task<ActionResult<List<BookingResponseDto>>> GetAll([FromQuery] BookingQuery query, CancellationToken ct) =>
            Ok(await _bookings.GetAllAsync(query, ct));

        // GET api/bookings/5
        [HttpGet("{id:int}")]
        [HasPermission(Permissions.Bookings.View)]
        public async Task<ActionResult<BookingResponseDto>> GetById(int id, CancellationToken ct) =>
            Found(await _bookings.GetByIdAsync(id, ct));

        // POST api/bookings
        [HttpPost]
        [HasPermission(Permissions.Bookings.Create)]
        public Task<ActionResult<BookingResponseDto>> Create(CreateBookingDto request, CancellationToken ct) =>
            Run<BookingResponseDto>(async () =>
            {
                var booking = await _bookings.CreateAsync(request.CustomerId!.Value, request, ct);
                return CreatedAtAction(nameof(GetById), new { id = booking.Id }, booking);
            });

        // PUT api/bookings/5  (change room, dates, guests, notes; Confirmed bookings only)
        [HttpPut("{id:int}")]
        [HasPermission(Permissions.Bookings.Update)]
        public Task<ActionResult<BookingResponseDto>> Update(int id, BookingDto request, CancellationToken ct) =>
            Run<BookingResponseDto>(async () => Found(await _bookings.UpdateAsync(id, request, ct)));

        // POST api/bookings/5/check-in
        [HttpPost("{id:int}/check-in")]
        [HasPermission(Permissions.Bookings.Update)]
        public Task<ActionResult<BookingResponseDto>> CheckIn(int id, CancellationToken ct) =>
            Run<BookingResponseDto>(async () => Found(await _bookings.CheckInAsync(id, ct)));

        // POST api/bookings/5/check-out
        [HttpPost("{id:int}/check-out")]
        [HasPermission(Permissions.Bookings.Update)]
        public Task<ActionResult<BookingResponseDto>> CheckOut(int id, CancellationToken ct) =>
            Run<BookingResponseDto>(async () => Found(await _bookings.CheckOutAsync(id, ct)));

        // POST api/bookings/5/cancel
        [HttpPost("{id:int}/cancel")]
        [HasPermission(Permissions.Bookings.Update)]
        public Task<ActionResult<BookingResponseDto>> Cancel(int id, CancellationToken ct) =>
            Run<BookingResponseDto>(async () => Found(await _bookings.CancelAsync(id, null, ct)));

        // PUT api/bookings/5/discount  { "type": 1, "value": 10, "reason": "Corporate rate" }
        [HttpPut("{id:int}/discount")]
        [HasPermission(Permissions.Bookings.Discount)]
        public Task<ActionResult<BookingResponseDto>> SetDiscount(int id, SetDiscountDto request, CancellationToken ct) =>
            Run<BookingResponseDto>(async () => Found(await _bookings.SetDiscountAsync(id, request, ct)));

        // DELETE api/bookings/5  (mistakes only; normally cancel)
        [HttpDelete("{id:int}")]
        [HasPermission(Permissions.Bookings.Delete)]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            try
            {
                return await _bookings.DeleteAsync(id, ct) ? NoContent() : NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message });
            }
        }

        // ---------- Signed-in customer's own bookings ----------

        // GET api/bookings/my
        [HttpGet("my")]
        public async Task<ActionResult<List<BookingResponseDto>>> GetMine(CancellationToken ct)
        {
            if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
            return Ok(await _bookings.GetForCustomerAsync(customerId, ct));
        }

        // POST api/bookings/my
        [HttpPost("my")]
        public Task<ActionResult<BookingResponseDto>> CreateMine(BookingDto request, CancellationToken ct) =>
            Run<BookingResponseDto>(async () =>
            {
                if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
                var booking = await _bookings.CreateAsync(customerId, request, ct);
                return Created($"/api/bookings/my", booking);
            });

        // POST api/bookings/my/5/cancel
        [HttpPost("my/{id:int}/cancel")]
        public Task<ActionResult<BookingResponseDto>> CancelMine(int id, CancellationToken ct) =>
            Run<BookingResponseDto>(async () =>
            {
                if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
                return Found(await _bookings.CancelAsync(id, customerId, ct));
            });

        // ---------- Helpers ----------

        private async Task<int?> CurrentCustomerIdAsync(CancellationToken ct)
        {
            if (!int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var userId)) return null;
            return (await _customers.GetByUserIdAsync(userId, ct))?.Id;
        }

        private ObjectResult NotCustomer() =>
            NotFound(new { Message = "This login is not linked to a customer." });

        private ActionResult<BookingResponseDto> Found(BookingResponseDto? booking) =>
            booking is null ? NotFound() : Ok(booking);

        // Turns service exceptions into HTTP answers
        private async Task<ActionResult<T>> Run<T>(Func<Task<ActionResult<T>>> action)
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
