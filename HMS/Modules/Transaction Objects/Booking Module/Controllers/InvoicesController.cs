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
    public class InvoicesController : ControllerBase
    {
        private readonly IInvoiceService _invoices;
        private readonly ICustomerService _customers;

        public InvoicesController(IInvoiceService invoices, ICustomerService customers)
        {
            _invoices = invoices;
            _customers = customers;
        }

        // ---------- Staff ----------

        // POST api/bookings/5/invoice  -> issue (or return the already issued) invoice for a checked-out booking.
        // Check-out issues it automatically; this is for bookings checked out before the hotel details were set.
        [HttpPost("bookings/{bookingId:int}/invoice")]
        [HasPermission(Permissions.Invoices.Create)]
        public async Task<ActionResult<InvoiceResponseDto>> Generate(int bookingId, CancellationToken ct)
        {
            try
            {
                var invoice = await _invoices.GenerateAsync(bookingId, ct);
                return invoice is null ? NotFound() : Ok(invoice);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message });
            }
        }

        // GET api/bookings/5/invoice  -> the room invoice
        [HttpGet("bookings/{bookingId:int}/invoice")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<ActionResult<InvoiceResponseDto>> GetForBooking(int bookingId, CancellationToken ct) =>
            Found(await _invoices.GetByBookingAsync(bookingId, null, ct));

        // GET api/bookings/5/invoices  -> room invoice + restaurant / damage / ... invoices
        [HttpGet("bookings/{bookingId:int}/invoices")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<ActionResult<List<InvoiceResponseDto>>> GetAllForBooking(int bookingId, CancellationToken ct) =>
            Ok(await _invoices.GetAllForBookingAsync(bookingId, null, ct));

        // GET api/invoices/7
        [HttpGet("invoices/{id:int}")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<ActionResult<InvoiceResponseDto>> GetById(int id, CancellationToken ct) =>
            Found(await _invoices.GetByIdAsync(id, null, ct));

        // GET api/invoices/7/html  -> printable invoice (browser: Print / Save as PDF)
        [HttpGet("invoices/{id:int}/html")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<IActionResult> GetHtml(int id, CancellationToken ct) =>
            Html(await _invoices.GetByIdAsync(id, null, ct));

        // GET api/invoices?from=2026-12-01&to=2026-12-31&b2b=true  -> invoices + GST totals for the period
        [HttpGet("invoices")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<ActionResult<InvoiceReportDto>> Report([FromQuery] InvoiceQuery query, CancellationToken ct) =>
            Ok(await _invoices.GetReportAsync(query, ct));

        // ---------- Signed-in customer ----------

        // GET api/bookings/my/5/invoice
        [HttpGet("bookings/my/{bookingId:int}/invoice")]
        public async Task<ActionResult<InvoiceResponseDto>> GetMine(int bookingId, CancellationToken ct)
        {
            if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
            return Found(await _invoices.GetByBookingAsync(bookingId, customerId, ct));
        }

        // GET api/bookings/my/5/invoice/html
        [HttpGet("bookings/my/{bookingId:int}/invoice/html")]
        public async Task<IActionResult> GetMineHtml(int bookingId, CancellationToken ct)
        {
            if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
            return Html(await _invoices.GetByBookingAsync(bookingId, customerId, ct));
        }

        // GET api/bookings/my/5/invoices  -> all my invoices for that stay
        [HttpGet("bookings/my/{bookingId:int}/invoices")]
        public async Task<ActionResult<List<InvoiceResponseDto>>> GetAllMine(int bookingId, CancellationToken ct)
        {
            if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
            return Ok(await _invoices.GetAllForBookingAsync(bookingId, customerId, ct));
        }

        // GET api/bookings/my/invoices/9/html  -> any of my invoices, printable
        [HttpGet("bookings/my/invoices/{id:int}/html")]
        public async Task<IActionResult> GetMineByIdHtml(int id, CancellationToken ct)
        {
            if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
            return Html(await _invoices.GetByIdAsync(id, customerId, ct));
        }

        // ---------- Helpers ----------

        private async Task<int?> CurrentCustomerIdAsync(CancellationToken ct)
        {
            if (!int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var userId)) return null;
            return (await _customers.GetByUserIdAsync(userId, ct))?.Id;
        }

        private ObjectResult NotCustomer() => NotFound(new { Message = "This login is not linked to a customer." });

        private ActionResult<InvoiceResponseDto> Found(InvoiceResponseDto? invoice) =>
            invoice is null ? NotFound() : Ok(invoice);

        private IActionResult Html(InvoiceResponseDto? invoice) =>
            invoice is null ? NotFound() : Content(InvoiceHtml.Render(invoice), "text/html; charset=utf-8");
    }
}
