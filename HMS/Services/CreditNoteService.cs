using HMS.Modules.Transaction_Objects;
using HMS.Modules.Transaction_Objects.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HMS.Services
{
    public class CreditNoteService : ICreditNoteService
    {
        private readonly IDbContextService _db;
        private readonly IPaymentService _payments;
        private readonly InvoiceSettings _settings;
        private readonly TimeProvider _time;
        private readonly ILoggerService<CreditNoteService> _logger;

        public CreditNoteService(IDbContextService db, IPaymentService payments, IOptions<InvoiceSettings> settings,
                                 TimeProvider time, ILoggerService<CreditNoteService> logger)
        {
            _db = db;
            _payments = payments;
            _settings = settings.Value;
            _time = time;
            _logger = logger;
        }

        private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

        private IQueryable<CreditNoteModel> Notes =>
            _db.CreditNotes.AsNoTracking().Include(c => c.Invoice).Include(c => c.CreatedBy);

        // ---------- Issue ----------

        public async Task<CreditNoteIssuedDto?> IssueAsync(int invoiceId, IssueCreditNoteDto request, int? userId, CancellationToken ct = default)
        {
            var amount = request.Amount ?? throw new ArgumentException("Amount is required.");
            if (amount <= 0 || decimal.Round(amount, 2) != amount)
                throw new ArgumentException("Amount must be positive with at most 2 decimal places.");
            if (string.IsNullOrWhiteSpace(request.Reason))
                throw new ArgumentException("A reason is required on a credit note.");

            var invoice = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
            if (invoice is null) return null;
            if (invoice.BookingId is null)
                throw new InvalidOperationException("Credit notes aren't supported yet for walk-in restaurant bills (no booking to adjust).");

            // GST allows credit notes until 30 November after the end of the invoice's financial year
            var deadline = new DateOnly(int.Parse(invoice.FinancialYear[..4]) + 1, 11, 30);
            if (Today > deadline)
                throw new InvalidOperationException($"Credit notes for invoices of {invoice.FinancialYear} could only be issued until {deadline:dd-MMM-yyyy}.");

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            // Lock the booking: credit notes and payments for the same booking take turns
            var booking = await _db.Bookings
                .FromSqlInterpolated($"SELECT * FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE Id = {invoice.BookingId}")
                .FirstAsync(ct);

            // What's still creditable = invoice + debit notes - earlier credit notes
            var earlier = await _db.CreditNotes.Where(c => c.InvoiceId == invoiceId).ToListAsync(ct);
            var debits = await _db.DebitNotes.Where(d => d.InvoiceId == invoiceId).ToListAsync(ct);
            var left = (
                Total:   invoice.TotalAmount   + debits.Sum(d => d.TotalAmount)   - earlier.Sum(c => c.TotalAmount),
                Taxable: invoice.TaxableAmount + debits.Sum(d => d.TaxableAmount) - earlier.Sum(c => c.TaxableAmount),
                Cgst:    invoice.CgstAmount    + debits.Sum(d => d.CgstAmount)    - earlier.Sum(c => c.CgstAmount),
                Sgst:    invoice.SgstAmount    + debits.Sum(d => d.SgstAmount)    - earlier.Sum(c => c.SgstAmount));

            if (left.Total <= 0)
                throw new InvalidOperationException($"Invoice {invoice.InvoiceNumber} is already fully credited.");
            if (amount > left.Total)
                throw new ArgumentException($"Amount is more than the {left.Total:0.00} left on invoice {invoice.InvoiceNumber}.");

            var (taxable, cgst, sgst) = amount == left.Total
                ? (left.Taxable, left.Cgst, left.Sgst)   // last one takes exactly what's left: no paisa drift
                : Split(amount, invoice.GstRatePercent);

            var fy = InvoiceService.FinancialYear(Today);
            var sequence = (await _db.Database
                .SqlQuery<int>($"SELECT ISNULL(MAX(Sequence), 0) + 1 AS [Value] FROM CreditNotes WITH (UPDLOCK, HOLDLOCK) WHERE FinancialYear = {fy}")
                .ToListAsync(ct))[0];
            var number = $"{_settings.CreditNotePrefix}/{fy[2..4]}-{fy[5..]}/{sequence:D5}";
            if (number.Length > 16)
                throw new InvalidOperationException($"Credit note number '{number}' is longer than 16 characters. Shorten Invoice:CreditNotePrefix.");

            var note = new CreditNoteModel
            {
                CreditNoteNumber = number,
                FinancialYear = fy,
                Sequence = sequence,
                CreditNoteDate = Today,
                InvoiceId = invoice.Id,
                BookingId = booking.Id,
                Reason = request.Reason.Trim(),
                TaxableAmount = taxable,
                GstRatePercent = invoice.GstRatePercent,
                CgstAmount = cgst,
                SgstAmount = sgst,
                TotalAmount = amount,
                CreatedByUserId = userId
            };
            _db.CreditNotes.Add(note);
            booking.CreditedAmount += amount;   // guest now owes less -> shows as refund due
            await _db.SaveChangesAsync(ct);

            // Optionally pay it back in the same step (PaymentService joins this transaction)
            var refunded = 0m;
            if (request.Refund?.Method is PaymentMethod method)
            {
                await _payments.RecordRefundAsync(booking.Id, new RecordPaymentDto
                {
                    Amount = amount,
                    Method = method,
                    Reference = request.Refund.Reference,
                    Notes = $"Credit note {number}"
                }, userId, ct);
                refunded = amount;
            }

            await tx.CommitAsync(ct);

            _logger.LogInformation($"Credit note {number} for {amount:0.00} on invoice {invoice.InvoiceNumber} ({note.Reason})" +
                                   (refunded > 0 ? $"; refunded {refunded:0.00}" : ""));

            note.Invoice = invoice;
            return new CreditNoteIssuedDto
            {
                CreditNote = note.ToResponse(),
                RefundedAmount = refunded,
                InvoiceTotal = invoice.TotalAmount,
                TotalCredited = booking.CreditedAmount,
                BookingBalance = booking.Balance,
                PaymentStatusName = booking.PaymentStatus.ToString()
            };
        }

        // Splits a GST-inclusive amount back into taxable + CGST + SGST at the given rate
        private static (decimal Taxable, decimal Cgst, decimal Sgst) Split(decimal amount, decimal gstRatePercent)
        {
            var taxable = Math.Round(amount / (1 + gstRatePercent / 100), 2, MidpointRounding.AwayFromZero);
            var gst = amount - taxable;
            var cgst = Math.Round(gst / 2, 2, MidpointRounding.AwayFromZero);
            return (taxable, cgst, gst - cgst);
        }

        // ---------- Read ----------

        public async Task<CreditNoteResponseDto?> GetByIdAsync(int id, int? customerId = null, CancellationToken ct = default) =>
            (await Notes.FirstOrDefaultAsync(c => c.Id == id && (customerId == null || c.Invoice.CustomerId == customerId), ct))?.ToResponse();

        public async Task<List<CreditNoteResponseDto>> GetForInvoiceAsync(int invoiceId, CancellationToken ct = default) =>
            (await Notes.Where(c => c.InvoiceId == invoiceId).OrderBy(c => c.Id).ToListAsync(ct)).Select(c => c.ToResponse()).ToList();

        public async Task<List<CreditNoteResponseDto>> GetForBookingAsync(int bookingId, int? customerId = null, CancellationToken ct = default) =>
            (await Notes.Where(c => c.BookingId == bookingId && (customerId == null || c.Invoice.CustomerId == customerId))
                        .OrderBy(c => c.Id).ToListAsync(ct)).Select(c => c.ToResponse()).ToList();
    }
}
