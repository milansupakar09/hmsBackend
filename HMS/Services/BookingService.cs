using System.Data;
using HMS.Models.AccomodationModule;
using HMS.Modules.Transaction_Objects;
using HMS.Modules.Transaction_Objects.DTOs;
using HMS.Services.Notifications;
using Microsoft.EntityFrameworkCore;

namespace HMS.Services
{
    public class BookingService : IBookingService
    {
        public const int MaxNights = 60;

        private readonly IDbContextService _db;
        private readonly TimeProvider _time;
        private readonly ILoggerService<BookingService> _logger;
        private readonly BookingPricing _pricing;
        private readonly IInvoiceService _invoices;
        private readonly Notifications.INotificationService _notify;
        private readonly Notifications.NotificationTemplates _templates;

        public BookingService(IDbContextService db, TimeProvider time, ILoggerService<BookingService> logger,
                              BookingPricing pricing, IInvoiceService invoices,
                              Notifications.INotificationService notify, Notifications.NotificationTemplates templates)
        {
            _notify = notify;
            _templates = templates;
            _db = db;
            _time = time;
            _logger = logger;
            _pricing = pricing;
            _invoices = invoices;
        }

        // Hotel's local date
        private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

        private IQueryable<BookingModel> Bookings => _db.Bookings.Include(b => b.Customer).Include(b => b.Room);

        // ---------- Read ----------

        public async Task<List<BookingResponseDto>> GetAllAsync(BookingQuery q, CancellationToken ct = default)
        {
            var query = Bookings.AsNoTracking();

            if (q.CustomerId is not null) query = query.Where(b => b.CustomerId == q.CustomerId);
            if (q.RoomId is not null) query = query.Where(b => b.RoomId == q.RoomId);
            if (q.Status is not null) query = query.Where(b => b.Status == q.Status);
            if (q.From is not null) query = query.Where(b => b.CheckOut > q.From);  // overlaps [From, To]
            if (q.To is not null) query = query.Where(b => b.CheckIn <= q.To);

            var list = await query.OrderBy(b => b.CheckIn).ThenBy(b => b.Room.RoomNumber).ToListAsync(ct);
            return list.Select(b => b.ToResponse()).ToList();
        }

        public async Task<BookingResponseDto?> GetByIdAsync(int id, CancellationToken ct = default) =>
            (await Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct))?.ToResponse();

        public async Task<List<BookingResponseDto>> GetForCustomerAsync(int customerId, CancellationToken ct = default)
        {
            var list = await Bookings.AsNoTracking()
                .Where(b => b.CustomerId == customerId)
                .OrderByDescending(b => b.CheckIn)
                .ToListAsync(ct);
            return list.Select(b => b.ToResponse()).ToList();
        }

        public async Task<List<AvailableRoomDto>> GetAvailableRoomsAsync(DateOnly checkIn, DateOnly checkOut, int guests, RoomCategory? category, CancellationToken ct = default)
        {
            ValidateDates(checkIn, checkOut, allowPastCheckIn: false);

            var nights = checkOut.DayNumber - checkIn.DayNumber;
            var rooms = _db.Rooms.AsNoTracking()
                .Where(r => r.IsActive && r.PricePerNight > 0 && (r.GuestCapacity == null || r.GuestCapacity >= guests))
                .Where(r => !_db.Bookings.Any(b => b.RoomId == r.Id
                                                && b.Status != BookingStatus.Cancelled
                                                && b.CheckIn < checkOut && checkIn < b.CheckOut));
            if (category is not null)
                rooms = rooms.Where(r => r.Category == category);

            var list = await rooms.OrderBy(r => r.RoomNumber).Select(r => new AvailableRoomDto
            {
                RoomId = r.Id,
                RoomNumber = r.RoomNumber,
                Category = r.Category,
                GuestCapacity = r.GuestCapacity,
                VentilationType = r.ventilationType,
                IsReady = r.IsReady,
                PricePerNight = r.PricePerNight,
                Nights = nights
            }).ToListAsync(ct);

            // Price + GST for the whole stay (no discount: staff add those to the booking)
            foreach (var room in list)
            {
                var q = _pricing.Quote(room.PricePerNight, nights, room.Category);
                room.Subtotal = q.Subtotal;
                room.GstRatePercent = q.GstRatePercent;
                room.GstAmount = q.GstAmount;
                room.TotalForStay = q.Total;
            }
            return list;
        }

        // ---------- Create / update ----------

        public async Task<BookingResponseDto> CreateAsync(int customerId, BookingRequestBase request, CancellationToken ct = default)
        {
            var (roomId, checkIn, checkOut) = Unpack(request);
            ValidateDates(checkIn, checkOut, allowPastCheckIn: false);

            if (!await _db.Customers.AnyAsync(c => c.Id == customerId, ct))
                throw new ArgumentException($"Customer {customerId} does not exist.");

            // Serializable: two requests can't both see the room as free and both book it
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

            var room = await ValidateRoomAsync(roomId, request.Guests, ct);
            await EnsureRoomFreeAsync(roomId, checkIn, checkOut, excludeBookingId: null, ct);

            var booking = new BookingModel
            {
                CustomerId = customerId,
                RoomId = roomId,
                CheckIn = checkIn,
                CheckOut = checkOut,
                Guests = request.Guests,
                Notes = Clean(request.Notes),
                RatePerNight = room.PricePerNight   // price is locked in now
            };
            _pricing.Apply(booking, room.Category);
            _db.Bookings.Add(booking);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation($"Booking {booking.Id}: customer {customerId}, room {roomId}, {checkIn:yyyy-MM-dd} to {checkOut:yyyy-MM-dd}");

            await _notify.NotifyCustomerAsync(customerId, NotificationEvents.BookingConfirmed,
                name => _templates.BookingConfirmed(name, booking.Id, room.RoomNumber, checkIn, checkOut, booking.Nights, booking.TotalAmount),
                "Booking", booking.Id, ct);

            return (await GetByIdAsync(booking.Id, ct))!;
        }

        public async Task<BookingResponseDto?> UpdateAsync(int id, BookingRequestBase request, CancellationToken ct = default)
        {
            var (roomId, checkIn, checkOut) = Unpack(request);

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

            var booking = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
            if (booking is null) return null;
            RequireStatus(booking, BookingStatus.Confirmed, "edited");

            // Keeping an existing (now past) check-in date is fine; moving it into the past is not
            ValidateDates(checkIn, checkOut, allowPastCheckIn: checkIn == booking.CheckIn);
            var room = await ValidateRoomAsync(roomId, request.Guests, ct);
            await EnsureRoomFreeAsync(roomId, checkIn, checkOut, excludeBookingId: id, ct);

            // Same room keeps the agreed rate; moving to another room takes that room's current price
            if (booking.RoomId != roomId)
                booking.RatePerNight = room.PricePerNight;

            booking.RoomId = roomId;
            booking.CheckIn = checkIn;
            booking.CheckOut = checkOut;
            booking.Guests = request.Guests;
            booking.Notes = Clean(request.Notes);
            _pricing.Apply(booking, room.Category); // may leave a balance to pay, or a refund due
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation($"Booking {id} updated");
            return await GetByIdAsync(id, ct);
        }

        // ---------- Status changes ----------

        public async Task<BookingResponseDto?> CheckInAsync(int id, CancellationToken ct = default)
        {
            var booking = await Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
            if (booking is null) return null;

            RequireStatus(booking, BookingStatus.Confirmed, "checked in");
            if (Today < booking.CheckIn)
                throw new InvalidOperationException($"Check-in opens on {booking.CheckIn:yyyy-MM-dd}.");
            if (Today >= booking.CheckOut)
                throw new InvalidOperationException("The stay's dates have passed. Edit or cancel the booking.");
            if (!booking.Room.IsActive || !booking.Room.IsReady)
                throw new InvalidOperationException($"Room {booking.Room.RoomNumber} is not ready yet.");

            booking.Status = BookingStatus.CheckedIn;
            booking.CheckedInAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation($"Booking {id} checked in");
            return booking.ToResponse();
        }

        public async Task<BookingResponseDto?> CheckOutAsync(int id, CancellationToken ct = default)
        {
            var booking = await Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
            if (booking is null) return null;

            RequireStatus(booking, BookingStatus.CheckedIn, "checked out");

            // Leaving early frees the remaining nights for other bookings
            var lastDay = Today > booking.CheckIn ? Today : booking.CheckIn.AddDays(1);
            if (lastDay < booking.CheckOut)
                booking.CheckOut = lastDay;
            _pricing.Apply(booking, booking.Room.Category); // only nights actually stayed are charged

            // The bill must be settled before the guest leaves (nothing is saved if not)
            if (booking.Balance > 0)
                throw new InvalidOperationException($"Outstanding balance of {booking.Balance:0.00}. Record the payment before checking out.");

            booking.Status = BookingStatus.CheckedOut;
            booking.CheckedOutAt = DateTime.UtcNow;
            booking.Room.IsReady = false; // needs housekeeping before the next guest

            // Check-out and its GST invoice succeed or fail together
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await _db.SaveChangesAsync(ct);

            var invoiceNumbers = new List<string>();
            if (_invoices.IsConfigured)
            {
                if ((await _invoices.GenerateAsync(id, ct))?.InvoiceNumber is string roomInvoice)
                    invoiceNumbers.Add(roomInvoice);

                // Restaurant, damage, ... charges get their own invoices (one per charge type)
                var chargeInvoices = await _invoices.GenerateChargeInvoicesAsync(id, ct) ?? new();
                invoiceNumbers.AddRange(chargeInvoices.Select(i => i.InvoiceNumber));
            }
            else
                _logger.LogWarning($"Booking {id} checked out without an invoice: hotel details are not set in appsettings (Invoice / Gst:Gstin).");

            await tx.CommitAsync(ct);

            _logger.LogInformation($"Booking {id} checked out; room {booking.Room.RoomNumber} marked not ready" +
                                   (invoiceNumbers.Count == 0 ? "" : $"; invoice(s) {string.Join(", ", invoiceNumbers)}"));

            // Thank-you to the guest with their invoice numbers; housekeeping gets the room to clean
            await _notify.NotifyCustomerAsync(booking.CustomerId, NotificationEvents.CheckedOut,
                name => _templates.CheckedOut(name, id, invoiceNumbers, booking.NetTotal, booking.Balance), "Booking", id, ct);
            await _notify.NotifyRoleAsync("Housekeeping", NotificationEvents.RoomNeedsCleaning,
                _templates.RoomNeedsCleaning(booking.Room.RoomNumber, id), "Room", booking.RoomId, ct);

            return booking.ToResponse();
        }

        public async Task<BookingResponseDto?> CancelAsync(int id, int? customerId = null, CancellationToken ct = default)
        {
            var booking = await Bookings.FirstOrDefaultAsync(b => b.Id == id && (customerId == null || b.CustomerId == customerId), ct);
            if (booking is null) return null;

            RequireStatus(booking, BookingStatus.Confirmed, "cancelled");
            if (customerId is not null && Today > booking.CheckIn)
                throw new InvalidOperationException("Bookings can only be cancelled up to the check-in date. Please contact the front desk.");

            booking.Status = BookingStatus.Cancelled;
            booking.CancelledAt = DateTime.UtcNow;
            _pricing.Apply(booking, booking.Room.Category); // 0: anything already paid shows as a refund due
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation($"Booking {id} cancelled{(customerId is null ? "" : " by the customer")}");

            var refundDue = Math.Max(0, -booking.Balance);
            await _notify.NotifyCustomerAsync(booking.CustomerId, NotificationEvents.BookingCancelled,
                name => _templates.BookingCancelled(name, id, booking.CheckIn, refundDue), "Booking", id, ct);

            return booking.ToResponse();
        }

        public async Task<BookingResponseDto?> SetDiscountAsync(int id, SetDiscountDto request, CancellationToken ct = default)
        {
            var type = request.Type ?? throw new ArgumentException("Type is required.");
            var value = type == DiscountType.None ? 0 : request.Value ?? throw new ArgumentException("Value is required.");

            if (type == DiscountType.Percent && (value <= 0 || value > 100))
                throw new ArgumentException("A percent discount must be more than 0 and at most 100.");
            if (type == DiscountType.Amount && value <= 0)
                throw new ArgumentException("A discount amount must be more than 0.");
            if (decimal.Round(value, 2) != value)
                throw new ArgumentException("Discount can have at most 2 decimal places.");
            if (type != DiscountType.None && string.IsNullOrWhiteSpace(request.Reason))
                throw new ArgumentException("Give a reason for the discount.");

            var booking = await Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
            if (booking is null) return null;
            if (booking.Status is not (BookingStatus.Confirmed or BookingStatus.CheckedIn))
                throw new InvalidOperationException($"A {booking.Status} booking's price can't be changed.");

            booking.DiscountType = type;
            booking.DiscountValue = value;
            booking.DiscountReason = type == DiscountType.None ? null : request.Reason!.Trim();
            _pricing.Apply(booking, booking.Room.Category); // may leave a refund due if already paid
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation($"Booking {id} discount set to {type} {value} ({booking.DiscountReason}); total now {booking.TotalAmount:0.00}");
            return booking.ToResponse();
        }

        public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
        {
            var booking = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
            if (booking is null) return false;

            if (booking.Status is BookingStatus.CheckedIn or BookingStatus.CheckedOut)
                throw new InvalidOperationException("Bookings that were checked in are kept as history and can't be deleted.");
            if (await _db.Payments.AnyAsync(p => p.BookingId == id, ct))
                throw new InvalidOperationException("Booking has payments and can't be deleted. Cancel it instead.");

            _db.Bookings.Remove(booking);
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation($"Booking {id} deleted");
            return true;
        }

        // ---------- Rules ----------

        private static (int RoomId, DateOnly CheckIn, DateOnly CheckOut) Unpack(BookingRequestBase r) =>
            (r.RoomId ?? throw new ArgumentException("RoomId is required."),
             r.CheckIn ?? throw new ArgumentException("CheckIn is required."),
             r.CheckOut ?? throw new ArgumentException("CheckOut is required."));

        private void ValidateDates(DateOnly checkIn, DateOnly checkOut, bool allowPastCheckIn)
        {
            if (checkOut <= checkIn)
                throw new ArgumentException("CheckOut must be after CheckIn.");
            if (!allowPastCheckIn && checkIn < Today)
                throw new ArgumentException("CheckIn can't be in the past.");
            if (checkOut.DayNumber - checkIn.DayNumber > MaxNights)
                throw new ArgumentException($"A booking can be at most {MaxNights} nights.");
        }

        private async Task<Models.Business_Objects.Accomodation_Module.RoomModel> ValidateRoomAsync(int roomId, int guests, CancellationToken ct)
        {
            var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roomId, ct)
                       ?? throw new ArgumentException($"Room {roomId} does not exist.");
            if (!room.IsActive)
                throw new ArgumentException($"Room {room.RoomNumber} is not in use.");
            if (room.PricePerNight <= 0)
                throw new ArgumentException($"Room {room.RoomNumber} has no price set yet.");
            if (room.GuestCapacity is int capacity && guests > capacity)
                throw new ArgumentException($"Room {room.RoomNumber} holds at most {capacity} guest(s).");
            return room;
        }

        // Two stays overlap when each starts before the other ends.
        // Checking out on the day the next guest checks in is fine.
        private async Task EnsureRoomFreeAsync(int roomId, DateOnly checkIn, DateOnly checkOut, int? excludeBookingId, CancellationToken ct)
        {
            var clash = await _db.Bookings.AsNoTracking()
                .Where(b => b.RoomId == roomId
                         && b.Status != BookingStatus.Cancelled
                         && (excludeBookingId == null || b.Id != excludeBookingId)
                         && b.CheckIn < checkOut && checkIn < b.CheckOut)
                .OrderBy(b => b.CheckIn)
                .FirstOrDefaultAsync(ct);

            if (clash is not null)
                throw new InvalidOperationException(
                    $"Room is already booked from {clash.CheckIn:yyyy-MM-dd} to {clash.CheckOut:yyyy-MM-dd} (booking {clash.Id}).");
        }

        private static void RequireStatus(BookingModel booking, BookingStatus expected, string action)
        {
            if (booking.Status != expected)
                throw new InvalidOperationException($"A {booking.Status} booking can't be {action}.");
        }

        private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }
}
