using HMS.Modules.Security_Objects;
using HMS.Modules.Transaction_Objects.DTOs;
using HMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    [ApiController]
    [Route("api")]
    [Authorize]
    public class ChargesController : ControllerBase
    {
        private readonly IChargeService _charges;
        private readonly IInvoiceService _invoices;
        private readonly ICustomerService _customers;

        public ChargesController(IChargeService charges, IInvoiceService invoices, ICustomerService customers)
        {
            _charges = charges;
            _invoices = invoices;
            _customers = customers;
        }

        // GET api/charge-types  -> what can be charged, with SAC code and GST rate
        [HttpGet("charge-types")]
        [HasPermission(Permissions.Charges.View)]
        public ActionResult<IReadOnlyList<ChargeTypeDto>> Types() => Ok(_charges.GetTypes());

        // GET api/bookings/5/charges
        [HttpGet("bookings/{bookingId:int}/charges")]
        [HasPermission(Permissions.Charges.View)]
        public async Task<ActionResult<List<ChargeResponseDto>>> GetForBooking(int bookingId, CancellationToken ct)
        {
            var list = await _charges.GetForBookingAsync(bookingId, null, ct);
            return list is null ? NotFound() : Ok(list);
        }

        // POST api/bookings/5/charges  { "type": "Restaurant", "description": "Dinner", "unitPrice": 850 }
        [HttpPost("bookings/{bookingId:int}/charges")]
        [HasPermission(Permissions.Charges.Create)]
        public Task<ActionResult<ChargePostedDto>> Add(int bookingId, PostChargeDto request, CancellationToken ct) =>
            Run<ChargePostedDto>(async () =>
            {
                var result = await _charges.AddAsync(bookingId, request, CurrentUserId(), ct);
                return result is null ? NotFound() : Ok(result);
            });

        // DELETE api/bookings/5/charges/12  (only before it's invoiced)
        [HttpDelete("bookings/{bookingId:int}/charges/{chargeId:int}")]
        [HasPermission(Permissions.Charges.Delete)]
        public Task<ActionResult<ChargePostedDto>> Delete(int bookingId, int chargeId, CancellationToken ct) =>
            Run<ChargePostedDto>(async () =>
            {
                var result = await _charges.DeleteAsync(bookingId, chargeId, ct);
                return result is null ? NotFound() : Ok(result);
            });

        // POST api/bookings/5/charge-invoices  -> bill all charges not yet invoiced, one invoice per charge type.
        // Check-out does this automatically; use it for charges added later (e.g. damage found after check-out).
        [HttpPost("bookings/{bookingId:int}/charge-invoices")]
        [HasPermission(Permissions.Invoices.Create)]
        public Task<ActionResult<List<InvoiceResponseDto>>> Invoice(int bookingId, CancellationToken ct) =>
            Run<List<InvoiceResponseDto>>(async () =>
            {
                var list = await _invoices.GenerateChargeInvoicesAsync(bookingId, ct);
                return list is null ? NotFound() : Ok(list);
            });

        // GET api/bookings/my/5/charges
        [HttpGet("bookings/my/{bookingId:int}/charges")]
        public async Task<ActionResult<List<ChargeResponseDto>>> GetMine(int bookingId, CancellationToken ct)
        {
            if (CurrentUserId() is not int userId) return Unauthorized();
            var customer = await _customers.GetByUserIdAsync(userId, ct);
            if (customer is null) return NotFound(new { Message = "This login is not linked to a customer." });

            var list = await _charges.GetForBookingAsync(bookingId, customer.Id, ct);
            return list is null ? NotFound() : Ok(list);
        }

        private int? CurrentUserId() =>
            int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var id) ? id : null;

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
