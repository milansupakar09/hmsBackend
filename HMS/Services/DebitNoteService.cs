using HMS.Modules.Transaction_Objects;
using HMS.Modules.Transaction_Objects.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HMS.Services
{
    public class DebitNoteService : IDebitNoteService
    {
        private readonly IDbContextService _db;
        private readonly IPaymentService _payments;
        private readonly BookingPricing _pricing;
        private readonly InvoiceSettings _settings;
        private readonly TimeProvider _time;
        private readonly ILoggerService<DebitNoteService> _logger;

        public DebitNoteService(IDbContextService db, IPaymentService payments, BookingPricing pricing,
                                IOptions<InvoiceSettings> settings, TimeProvider time, ILoggerService<DebitNoteService> logger)
        {
            _db = db;
            _payments = payments;
            _pricing = pricing;
            _settings = settings.Value;
            _time = time;
            _logger = logger;
        }

        private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

        private IQueryable<DebitNoteModel> Notes =>
            _db.DebitNotes.AsNoTracking().Include(d => d.Invoice).Include(d => d.CreatedBy);

        // ---------- Issue ----------

        public async Task<DebitNoteIssuedDto?> IssueAsync(int invoiceId, IssueDebitNoteDto request, int? userId, CancellationToken ct = default)
        {
            var taxable = request.TaxableAmount ?? throw new ArgumentException("TaxableAmount is required.");
            if (taxable <= 0 || decimal.Round(taxable, 2) != taxable)
                throw new ArgumentException("TaxableAmount must be positive with at most 2 decimal places.");
            if (string.IsNullOrWhiteSpace(request.Reason))
                throw new ArgumentException("A reason is required on a debit note.");

            var invoice = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
            if (invoice is null) return null;
            if (invoice.BookingId is null)
                throw new InvalidOperationException("Debit notes aren't supported yet for walk-in restaurant bills (no booking to adjust).");

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            // Lock the booking: notes and payments for the same booking take turns
            var booking = await _db.Bookings
                .FromSqlInterpolated($"SELECT * FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE Id = {invoice.BookingId}")
                .FirstAsync(ct);
            // Room invoices: the new per-night value must stay in the invoice's GST slab; otherwise the whole
            // stay should have been taxed at another rate and a debit note at the old rate would be wrong.
            // (Charges invoices have one fixed rate per charge type, so there's no slab to cross.)
            if (invoice.Kind == InvoiceKind.Room)
            {
                var category = await _db.Rooms.AsNoTracking().Where(r => r.Id == booking.RoomId).Select(r => r.Category).FirstAsync(ct);
                var credited = await _db.CreditNotes.Where(c => c.InvoiceId == invoiceId).SumAsync(c => c.TaxableAmount, ct);
                var debited = await _db.DebitNotes.Where(d => d.InvoiceId == invoiceId).SumAsync(d => d.TaxableAmount, ct);
                var newTaxable = invoice.TaxableAmount - credited + debited + taxable;
                var rateNeeded = _pricing.Quote(newTaxable / Math.Max(invoice.Nights, 1), 1, category).GstRatePercent;
                if (rateNeeded != invoice.GstRatePercent)
                    throw new InvalidOperationException(
                        $"This would make the stay {newTaxable / Math.Max(invoice.Nights, 1):0.00} per night, which is taxed at {rateNeeded:0.##}% " +
                        $"instead of the invoice's {invoice.GstRatePercent:0.##}%. Issue a full credit note and bill the stay again, or post it as a separate charge.");
            }

            var gst = Math.Round(taxable * invoice.GstRatePercent / 100, 2, MidpointRounding.AwayFromZero);
            var cgst = Math.Round(gst / 2, 2, MidpointRounding.AwayFromZero);
            var sgst = gst - cgst;

            var fy = InvoiceService.FinancialYear(Today);
            var sequence = (await _db.Database
                .SqlQuery<int>($"SELECT ISNULL(MAX(Sequence), 0) + 1 AS [Value] FROM DebitNotes WITH (UPDLOCK, HOLDLOCK) WHERE FinancialYear = {fy}")
                .ToListAsync(ct))[0];
            var number = $"{_settings.DebitNotePrefix}/{fy[2..4]}-{fy[5..]}/{sequence:D5}";
            if (number.Length > 16)
                throw new InvalidOperationException($"Debit note number '{number}' is longer than 16 characters. Shorten Invoice:DebitNotePrefix.");

            var note = new DebitNoteModel
            {
                DebitNoteNumber = number,
                FinancialYear = fy,
                Sequence = sequence,
                DebitNoteDate = Today,
                InvoiceId = invoice.Id,
                BookingId = booking.Id,
                Reason = request.Reason.Trim(),
                TaxableAmount = taxable,
                GstRatePercent = invoice.GstRatePercent,
                CgstAmount = cgst,
                SgstAmount = sgst,
                TotalAmount = taxable + gst,
                CreatedByUserId = userId
            };
            _db.DebitNotes.Add(note);
            booking.DebitedAmount += note.TotalAmount;   // guest now owes more
            await _db.SaveChangesAsync(ct);

            // Optionally collect it in the same step (PaymentService joins this transaction).
            // Only the new charge is collected here; any older balance stays open.
            var paid = 0m;
            if (request.Payment?.Method is PaymentMethod method)
            {
                paid = Math.Min(note.TotalAmount, booking.Balance);
                if (paid > 0)
                    await _payments.RecordPaymentAsync(booking.Id, new RecordPaymentDto
                    {
                        Amount = paid,
                        Method = method,
                        Reference = request.Payment.Reference,
                        Notes = $"Debit note {number}"
                    }, userId, ct);
            }

            await tx.CommitAsync(ct);

            _logger.LogInformation($"Debit note {number} for {note.TotalAmount:0.00} on invoice {invoice.InvoiceNumber} ({note.Reason})" +
                                   (paid > 0 ? $"; collected {paid:0.00}" : ""));

            note.Invoice = invoice;
            return new DebitNoteIssuedDto
            {
                DebitNote = note.ToResponse(),
                PaidAmount = paid,
                InvoiceTotal = invoice.TotalAmount,
                TotalDebited = booking.DebitedAmount,
                TotalCredited = booking.CreditedAmount,
                BookingBalance = booking.Balance,
                PaymentStatusName = booking.PaymentStatus.ToString()
            };
        }

        // ---------- Read ----------

        public async Task<DebitNoteResponseDto?> GetByIdAsync(int id, int? customerId = null, CancellationToken ct = default) =>
            (await Notes.FirstOrDefaultAsync(d => d.Id == id && (customerId == null || d.Invoice.CustomerId == customerId), ct))?.ToResponse();

        public async Task<List<DebitNoteResponseDto>> GetForInvoiceAsync(int invoiceId, CancellationToken ct = default) =>
            (await Notes.Where(d => d.InvoiceId == invoiceId).OrderBy(d => d.Id).ToListAsync(ct)).Select(d => d.ToResponse()).ToList();

        public async Task<List<DebitNoteResponseDto>> GetForBookingAsync(int bookingId, int? customerId = null, CancellationToken ct = default) =>
            (await Notes.Where(d => d.BookingId == bookingId && (customerId == null || d.Invoice.CustomerId == customerId))
                        .OrderBy(d => d.Id).ToListAsync(ct)).Select(d => d.ToResponse()).ToList();
    }
}
