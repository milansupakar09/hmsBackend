using HMS.Modules.Transaction_Objects;
using HMS.Modules.Transaction_Objects.DTOs;
using Microsoft.EntityFrameworkCore;

namespace HMS.Services
{
    public class PaymentService : IPaymentService
    {
        private readonly IDbContextService _db;
        private readonly TimeProvider _time;
        private readonly ILoggerService<PaymentService> _logger;
        private readonly BookingPricing _pricing;
        private readonly Notifications.INotificationService _notify;
        private readonly Notifications.NotificationTemplates _templates;

        public PaymentService(IDbContextService db, TimeProvider time, ILoggerService<PaymentService> logger, BookingPricing pricing,
                              Notifications.INotificationService notify, Notifications.NotificationTemplates templates)
        {
            _notify = notify;
            _templates = templates;
            _db = db;
            _time = time;
            _logger = logger;
            _pricing = pricing;
        }

        public async Task<BookingBillDto?> GetBillAsync(int bookingId, int? customerId = null, CancellationToken ct = default)
        {
            var booking = await _db.Bookings.AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == bookingId && (customerId == null || b.CustomerId == customerId), ct);
            if (booking is null) return null;

            var payments = await _db.Payments.AsNoTracking().Include(p => p.RecordedBy)
                .Where(p => p.BookingId == bookingId).ToListAsync(ct);
            return booking.ToBill(payments, _pricing.Gstin);
        }

        public Task<BookingBillDto?> RecordPaymentAsync(int bookingId, RecordPaymentDto request, int? recordedByUserId, CancellationToken ct = default) =>
            RecordAsync(bookingId, PaymentType.Payment, request, recordedByUserId, ct);

        public Task<BookingBillDto?> RecordRefundAsync(int bookingId, RecordPaymentDto request, int? recordedByUserId, CancellationToken ct = default) =>
            RecordAsync(bookingId, PaymentType.Refund, request, recordedByUserId, ct);

        private async Task<BookingBillDto?> RecordAsync(int bookingId, PaymentType type, RecordPaymentDto request, int? userId, CancellationToken ct)
        {
            var amount = request.Amount ?? throw new ArgumentException("Amount is required.");
            var method = request.Method ?? throw new ArgumentException("Method is required.");
            if (amount <= 0 || decimal.Round(amount, 2) != amount)
                throw new ArgumentException("Amount must be positive with at most 2 decimal places.");

            // Join the caller's transaction (e.g. a credit note with refund) or start our own
            var ownTx = _db.Database.CurrentTransaction is null ? await _db.Database.BeginTransactionAsync(ct) : null;
            try
            {
                var booking = await ApplyAsync(bookingId, type, amount, method, request, userId, ct);
                if (booking is null) return null;
                if (ownTx is not null) await ownTx.CommitAsync(ct);

                _logger.LogInformation($"{type} of {amount:0.00} ({method}) on booking {bookingId}; balance now {booking.Balance:0.00}");

                var balance = booking.Balance;
                if (type == PaymentType.Payment)
                    await _notify.NotifyCustomerAsync(booking.CustomerId, Notifications.NotificationEvents.PaymentReceived,
                        name => _templates.PaymentReceived(name, bookingId, amount, method.ToString(), balance), "Booking", bookingId, ct);
                else
                    await _notify.NotifyCustomerAsync(booking.CustomerId, Notifications.NotificationEvents.RefundIssued,
                        name => _templates.RefundIssued(name, bookingId, amount, method.ToString()), "Booking", bookingId, ct);

                return await GetBillAsync(bookingId, null, ct);
            }
            finally
            {
                if (ownTx is not null) await ownTx.DisposeAsync();
            }
        }

        // Checks the rules, records the payment/refund and updates the booking's AmountPaid
        private async Task<BookingModel?> ApplyAsync(int bookingId, PaymentType type, decimal amount, PaymentMethod method,
                                                     RecordPaymentDto request, int? userId, CancellationToken ct)
        {
            // UPDLOCK: payments for the same booking queue up here, so two cashiers
            // can't both take the "remaining balance" at the same moment
            var booking = await _db.Bookings
                .FromSqlInterpolated($"SELECT * FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE Id = {bookingId}")
                .FirstOrDefaultAsync(ct);
            if (booking is null) return null;

            if (type == PaymentType.Payment)
            {
                if (booking.Status == BookingStatus.Cancelled)
                    throw new InvalidOperationException("Booking is cancelled; no payment is due.");
                if (booking.Balance <= 0)
                    throw new InvalidOperationException("Nothing is owed on this booking.");
                if (amount > booking.Balance)
                    throw new ArgumentException($"Amount is more than the balance of {booking.Balance:0.00}.");

                booking.AmountPaid += amount;
            }
            else
            {
                if (amount > booking.AmountPaid)
                    throw new ArgumentException($"Can't refund more than the {booking.AmountPaid:0.00} paid.");

                // Once invoiced, a plain refund may only return money paid ON TOP of what's owed.
                // Giving back more lowers the invoiced value, which GST says needs a credit note.
                var invoiceId = await _db.Invoices.Where(i => i.BookingId == bookingId).Select(i => (int?)i.Id).FirstOrDefaultAsync(ct);
                if (invoiceId is not null)
                {
                    var overpaid = Math.Max(0, booking.AmountPaid - booking.NetTotal);
                    if (amount > overpaid)
                        throw new InvalidOperationException(
                            $"This booking is invoiced; only the overpaid {overpaid:0.00} can be refunded directly. " +
                            $"For more, issue a credit note: POST api/invoices/{invoiceId}/credit-notes.");
                }

                booking.AmountPaid -= amount;
            }

            _db.Payments.Add(new PaymentModel
            {
                BookingId = bookingId,
                Type = type,
                Amount = amount,
                Method = method,
                Reference = Clean(request.Reference),
                Notes = Clean(request.Notes),
                RecordedByUserId = userId
            });
            await _db.SaveChangesAsync(ct);
            return booking;
        }

        public async Task<PaymentReportDto> GetReportAsync(PaymentQuery q, CancellationToken ct = default)
        {
            var query = _db.Payments.AsNoTracking().Include(p => p.RecordedBy).AsQueryable();

            // Local days -> UTC range (PaidOn is stored in UTC)
            if (q.From is DateOnly from)
            {
                var fromUtc = ToUtc(from);
                query = query.Where(p => p.PaidOn >= fromUtc);
            }
            if (q.To is DateOnly to)
            {
                var toUtc = ToUtc(to.AddDays(1));
                query = query.Where(p => p.PaidOn < toUtc);
            }
            if (q.Method is not null) query = query.Where(p => p.Method == q.Method);
            if (q.Type is not null) query = query.Where(p => p.Type == q.Type);

            var payments = await query.OrderBy(p => p.PaidOn).ToListAsync(ct);

            static decimal Signed(PaymentModel p) => p.Type == PaymentType.Refund ? -p.Amount : p.Amount;
            return new PaymentReportDto
            {
                TotalReceived = payments.Where(p => p.Type == PaymentType.Payment).Sum(p => p.Amount),
                TotalRefunded = payments.Where(p => p.Type == PaymentType.Refund).Sum(p => p.Amount),
                NetByMethod = payments.GroupBy(p => p.Method.ToString()).ToDictionary(g => g.Key, g => g.Sum(Signed)),
                Payments = payments.Select(p => p.ToResponse()).ToList()
            };
        }

        private DateTime ToUtc(DateOnly localDay) =>
            TimeZoneInfo.ConvertTimeToUtc(localDay.ToDateTime(TimeOnly.MinValue), _time.LocalTimeZone);

        private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }
}
