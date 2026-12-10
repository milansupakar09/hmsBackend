using HMS.Modules.Transaction_Objects;
using HMS.Modules.Transaction_Objects.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HMS.Services
{
    public class ChargeService : IChargeService
    {
        private readonly IDbContextService _db;
        private readonly ChargeSettings _settings;
        private readonly TimeProvider _time;
        private readonly ILoggerService<ChargeService> _logger;

        public ChargeService(IDbContextService db, IOptions<ChargeSettings> settings, TimeProvider time, ILoggerService<ChargeService> logger)
        {
            _db = db;
            _settings = settings.Value;
            _time = time;
            _logger = logger;
        }

        private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

        public IReadOnlyList<ChargeTypeDto> GetTypes() => _settings.Effective.Select(t => new ChargeTypeDto
        {
            Code = t.Code,
            Name = t.Name,
            SacCode = t.SacCode,
            RatePercent = t.RatePercent,
            InvoicePrefix = t.InvoicePrefix
        }).ToList();

        public async Task<List<ChargeResponseDto>?> GetForBookingAsync(int bookingId, int? customerId = null, CancellationToken ct = default)
        {
            if (!await _db.Bookings.AnyAsync(b => b.Id == bookingId && (customerId == null || b.CustomerId == customerId), ct))
                return null;

            return (await _db.Charges.AsNoTracking().Include(c => c.CreatedBy)
                    .Where(c => c.BookingId == bookingId)
                    .OrderBy(c => c.ChargeDate).ThenBy(c => c.Id)
                    .ToListAsync(ct))
                .Select(c => c.ToResponse()).ToList();
        }

        public async Task<ChargePostedDto?> AddAsync(int bookingId, PostChargeDto request, int? userId, CancellationToken ct = default)
        {
            var type = _settings.Find(request.Type)
                       ?? throw new ArgumentException($"Unknown charge type '{request.Type}'. Use one of: {string.Join(", ", _settings.Effective.Select(t => t.Code))}.");
            var unitPrice = request.UnitPrice ?? throw new ArgumentException("UnitPrice is required.");
            if (decimal.Round(unitPrice, 2) != unitPrice || decimal.Round(request.Quantity, 2) != request.Quantity)
                throw new ArgumentException("UnitPrice and Quantity can have at most 2 decimal places.");

            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var booking = await LockBookingAsync(bookingId, ct);
            if (booking is null) return null;

            if (booking.Status is not (BookingStatus.CheckedIn or BookingStatus.CheckedOut))
                throw new InvalidOperationException($"Charges can be posted only while the guest is checked in, or after check-out (booking is {booking.Status}).");

            var date = request.ChargeDate ?? Today;
            if (date < booking.CheckIn || date > Today)
                throw new ArgumentException($"ChargeDate must be between check-in ({booking.CheckIn:yyyy-MM-dd}) and today.");

            var charge = NewCharge(type, request.Description, request.Quantity, unitPrice, date, userId);
            charge.BookingId = bookingId;
            _db.Charges.Add(charge);
            booking.ChargesAmount += charge.TotalAmount;
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation($"{type.Code} charge {charge.TotalAmount:0.00} posted on booking {bookingId}: {charge.Description}");
            return Result(charge.ToResponse(), booking);
        }

        public async Task<ChargePostedDto?> DeleteAsync(int bookingId, int chargeId, CancellationToken ct = default)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var booking = await LockBookingAsync(bookingId, ct);
            if (booking is null) return null;

            var charge = await _db.Charges.FirstOrDefaultAsync(c => c.Id == chargeId && c.BookingId == bookingId, ct);
            if (charge is null) return null;
            if (charge.InvoiceId is not null)
                throw new InvalidOperationException("This charge is already invoiced. Issue a credit note against that invoice instead.");

            _db.Charges.Remove(charge);
            booking.ChargesAmount -= charge.TotalAmount;
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation($"Charge {chargeId} ({charge.TotalAmount:0.00}) removed from booking {bookingId}");
            return Result(null, booking);
        }

        // Charges, payments and notes on the same booking take turns
        private Task<BookingModel?> LockBookingAsync(int bookingId, CancellationToken ct) =>
            _db.Bookings.FromSqlInterpolated($"SELECT * FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE Id = {bookingId}")
                        .FirstOrDefaultAsync(ct);

        private static ChargePostedDto Result(ChargeResponseDto? charge, BookingModel booking) => new()
        {
            Charge = charge,
            BookingChargesTotal = booking.ChargesAmount,
            BookingBalance = booking.Balance,
            PaymentStatusName = booking.PaymentStatus.ToString()
        };

        // One charge line with its GST worked out (caller sets BookingId / RestaurantOrderId)
        public static ChargeModel NewCharge(ChargeType type, string description, decimal quantity, decimal unitPrice, DateOnly date, int? userId)
        {
            var taxable = Money(quantity * unitPrice);
            var gst = Money(taxable * type.RatePercent / 100);
            var cgst = Money(gst / 2);
            return new ChargeModel
            {
                TypeCode = type.Code,
                TypeName = type.Name,
                SacCode = type.SacCode,
                Description = description.Trim(),
                Quantity = quantity,
                UnitPrice = unitPrice,
                TaxableAmount = taxable,
                GstRatePercent = type.RatePercent,
                CgstAmount = cgst,
                SgstAmount = gst - cgst,          // odd paisa goes to SGST so the halves add up
                TotalAmount = taxable + gst,
                ChargeDate = date,
                CreatedByUserId = userId
            };
        }

        private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    }
}
