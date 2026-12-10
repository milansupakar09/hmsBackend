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
    public class CreditNotesController : ControllerBase
    {
        private readonly ICreditNoteService _creditNotes;
        private readonly ICustomerService _customers;

        public CreditNotesController(ICreditNoteService creditNotes, ICustomerService customers)
        {
            _creditNotes = creditNotes;
            _customers = customers;
        }

        // ---------- Staff ----------

        // POST api/invoices/7/credit-notes
        //   { "amount": 1050, "reason": "AC not working", "refund": { "method": 2, "reference": "UPI-991" } }
        [HttpPost("invoices/{invoiceId:int}/credit-notes")]
        [HasPermission(Permissions.Invoices.CreditNote)]
        public async Task<ActionResult<CreditNoteIssuedDto>> Issue(int invoiceId, IssueCreditNoteDto request, CancellationToken ct)
        {
            try
            {
                var result = await _creditNotes.IssueAsync(invoiceId, request, CurrentUserId(), ct);
                return result is null
                    ? NotFound()
                    : CreatedAtAction(nameof(GetById), new { id = result.CreditNote.Id }, result);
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

        // GET api/invoices/7/credit-notes
        [HttpGet("invoices/{invoiceId:int}/credit-notes")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<ActionResult<List<CreditNoteResponseDto>>> GetForInvoice(int invoiceId, CancellationToken ct) =>
            Ok(await _creditNotes.GetForInvoiceAsync(invoiceId, ct));

        // GET api/credit-notes/3
        [HttpGet("credit-notes/{id:int}")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<ActionResult<CreditNoteResponseDto>> GetById(int id, CancellationToken ct)
        {
            var note = await _creditNotes.GetByIdAsync(id, null, ct);
            return note is null ? NotFound() : Ok(note);
        }

        // GET api/credit-notes/3/html  -> printable credit note
        [HttpGet("credit-notes/{id:int}/html")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<IActionResult> GetHtml(int id, CancellationToken ct) =>
            Html(await _creditNotes.GetByIdAsync(id, null, ct));

        // (Period totals of credit notes are in GET api/invoices?from=&to=)

        // ---------- Signed-in customer ----------

        // GET api/bookings/my/5/credit-notes
        [HttpGet("bookings/my/{bookingId:int}/credit-notes")]
        public async Task<ActionResult<List<CreditNoteResponseDto>>> GetMine(int bookingId, CancellationToken ct)
        {
            if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
            return Ok(await _creditNotes.GetForBookingAsync(bookingId, customerId, ct));
        }

        // GET api/bookings/my/credit-notes/3/html
        [HttpGet("bookings/my/credit-notes/{id:int}/html")]
        public async Task<IActionResult> GetMineHtml(int id, CancellationToken ct)
        {
            if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
            return Html(await _creditNotes.GetByIdAsync(id, customerId, ct));
        }

        // ---------- Helpers ----------

        private int? CurrentUserId() =>
            int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var id) ? id : null;

        private async Task<int?> CurrentCustomerIdAsync(CancellationToken ct) =>
            CurrentUserId() is int userId ? (await _customers.GetByUserIdAsync(userId, ct))?.Id : null;

        private ObjectResult NotCustomer() => NotFound(new { Message = "This login is not linked to a customer." });

        private IActionResult Html(CreditNoteResponseDto? note) =>
            note is null ? NotFound() : Content(InvoiceHtml.RenderCreditNote(note), "text/html; charset=utf-8");
    }
}
