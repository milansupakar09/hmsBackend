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
    public class DebitNotesController : ControllerBase
    {
        private readonly IDebitNoteService _debitNotes;
        private readonly ICustomerService _customers;

        public DebitNotesController(IDebitNoteService debitNotes, ICustomerService customers)
        {
            _debitNotes = debitNotes;
            _customers = customers;
        }

        // ---------- Staff ----------

        // POST api/invoices/7/debit-notes
        //   { "taxableAmount": 1000, "reason": "Minibar consumed", "payment": { "method": 0 } }
        [HttpPost("invoices/{invoiceId:int}/debit-notes")]
        [HasPermission(Permissions.Invoices.DebitNote)]
        public async Task<ActionResult<DebitNoteIssuedDto>> Issue(int invoiceId, IssueDebitNoteDto request, CancellationToken ct)
        {
            try
            {
                var result = await _debitNotes.IssueAsync(invoiceId, request, CurrentUserId(), ct);
                return result is null
                    ? NotFound()
                    : CreatedAtAction(nameof(GetById), new { id = result.DebitNote.Id }, result);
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

        // GET api/invoices/7/debit-notes
        [HttpGet("invoices/{invoiceId:int}/debit-notes")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<ActionResult<List<DebitNoteResponseDto>>> GetForInvoice(int invoiceId, CancellationToken ct) =>
            Ok(await _debitNotes.GetForInvoiceAsync(invoiceId, ct));

        // GET api/debit-notes/3
        [HttpGet("debit-notes/{id:int}")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<ActionResult<DebitNoteResponseDto>> GetById(int id, CancellationToken ct)
        {
            var note = await _debitNotes.GetByIdAsync(id, null, ct);
            return note is null ? NotFound() : Ok(note);
        }

        // GET api/debit-notes/3/html  -> printable debit note
        [HttpGet("debit-notes/{id:int}/html")]
        [HasPermission(Permissions.Invoices.View)]
        public async Task<IActionResult> GetHtml(int id, CancellationToken ct) =>
            Html(await _debitNotes.GetByIdAsync(id, null, ct));

        // (Period totals of debit notes are in GET api/invoices?from=&to=)

        // ---------- Signed-in customer ----------

        // GET api/bookings/my/5/debit-notes
        [HttpGet("bookings/my/{bookingId:int}/debit-notes")]
        public async Task<ActionResult<List<DebitNoteResponseDto>>> GetMine(int bookingId, CancellationToken ct)
        {
            if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
            return Ok(await _debitNotes.GetForBookingAsync(bookingId, customerId, ct));
        }

        // GET api/bookings/my/debit-notes/3/html
        [HttpGet("bookings/my/debit-notes/{id:int}/html")]
        public async Task<IActionResult> GetMineHtml(int id, CancellationToken ct)
        {
            if (await CurrentCustomerIdAsync(ct) is not int customerId) return NotCustomer();
            return Html(await _debitNotes.GetByIdAsync(id, customerId, ct));
        }

        // ---------- Helpers ----------

        private int? CurrentUserId() =>
            int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var id) ? id : null;

        private async Task<int?> CurrentCustomerIdAsync(CancellationToken ct) =>
            CurrentUserId() is int userId ? (await _customers.GetByUserIdAsync(userId, ct))?.Id : null;

        private ObjectResult NotCustomer() => NotFound(new { Message = "This login is not linked to a customer." });

        private IActionResult Html(DebitNoteResponseDto? note) =>
            note is null ? NotFound() : Content(InvoiceHtml.RenderDebitNote(note), "text/html; charset=utf-8");
    }
}
