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
    public class PaymentsController : ControllerBase
    {
        private readonly IPaymentService _payments;
        private readonly ICustomerService _customers;

        public PaymentsController(IPaymentService payments, ICustomerService customers)
        {
            _payments = payments;
            _customers = customers;
        }

        // GET api/bookings/5/payments  -> the bill: total, paid, balance and every payment/refund
        [HttpGet("bookings/{bookingId:int}/payments")]
        [HasPermission(Permissions.Payments.View)]
        public async Task<ActionResult<BookingBillDto>> GetBill(int bookingId, CancellationToken ct) =>
            Found(await _payments.GetBillAsync(bookingId, null, ct));

        // POST api/bookings/5/payments  { "amount": 2000, "method": 2, "reference": "UPI123" }
        [HttpPost("bookings/{bookingId:int}/payments")]
        [HasPermission(Permissions.Payments.Create)]
        public Task<ActionResult<BookingBillDto>> RecordPayment(int bookingId, RecordPaymentDto request, CancellationToken ct) =>
            Run(async () => Found(await _payments.RecordPaymentAsync(bookingId, request, CurrentUserId(), ct)));

        // POST api/bookings/5/refunds
        [HttpPost("bookings/{bookingId:int}/refunds")]
        [HasPermission(Permissions.Payments.Refund)]
        public Task<ActionResult<BookingBillDto>> RecordRefund(int bookingId, RecordPaymentDto request, CancellationToken ct) =>
            Run(async () => Found(await _payments.RecordRefundAsync(bookingId, request, CurrentUserId(), ct)));

        // GET api/payments?from=2026-12-02&to=2026-12-02&method=0  -> e.g. today's cash collection
        [HttpGet("payments")]
        [HasPermission(Permissions.Payments.View)]
        public async Task<ActionResult<PaymentReportDto>> Report([FromQuery] PaymentQuery query, CancellationToken ct) =>
            Ok(await _payments.GetReportAsync(query, ct));

        // GET api/bookings/my/5/payments  -> a customer's own bill
        [HttpGet("bookings/my/{bookingId:int}/payments")]
        public async Task<ActionResult<BookingBillDto>> GetMyBill(int bookingId, CancellationToken ct)
        {
            if (CurrentUserId() is not int userId) return Unauthorized();
            var customer = await _customers.GetByUserIdAsync(userId, ct);
            if (customer is null) return NotFound(new { Message = "This login is not linked to a customer." });

            return Found(await _payments.GetBillAsync(bookingId, customer.Id, ct));
        }

        // ---------- Helpers ----------

        private int? CurrentUserId() =>
            int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var id) ? id : null;

        private ActionResult<BookingBillDto> Found(BookingBillDto? bill) =>
            bill is null ? NotFound() : Ok(bill);

        private async Task<ActionResult<BookingBillDto>> Run(Func<Task<ActionResult<BookingBillDto>>> action)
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
