using HMS.Models.AccomodationModule;
using HMS.Modules.Transaction_Objects.DTOs;

namespace HMS.Services
{
    // Errors: ArgumentException -> 400 (bad input), InvalidOperationException -> 409 (room taken, wrong status).
    // Methods returning null / false mean "no booking with this id" (for that customer, where one is given).
    public interface IBookingService
    {
        Task<List<BookingResponseDto>> GetAllAsync(BookingQuery query, CancellationToken ct = default);

        Task<BookingResponseDto?> GetByIdAsync(int id, CancellationToken ct = default);

        Task<List<BookingResponseDto>> GetForCustomerAsync(int customerId, CancellationToken ct = default);

        // Active rooms that fit the guests and are free for the whole stay
        Task<List<AvailableRoomDto>> GetAvailableRoomsAsync(DateOnly checkIn, DateOnly checkOut, int guests, RoomCategory? category, CancellationToken ct = default);

        Task<BookingResponseDto> CreateAsync(int customerId, BookingRequestBase request, CancellationToken ct = default);

        // Only Confirmed bookings can be edited
        Task<BookingResponseDto?> UpdateAsync(int id, BookingRequestBase request, CancellationToken ct = default);

        Task<BookingResponseDto?> CheckInAsync(int id, CancellationToken ct = default);

        Task<BookingResponseDto?> CheckOutAsync(int id, CancellationToken ct = default);

        // customerId set = a customer cancelling their own booking (stricter rules)
        Task<BookingResponseDto?> CancelAsync(int id, int? customerId = null, CancellationToken ct = default);

        // Sets or removes (Type = None) the discount, then re-prices the booking incl. GST
        Task<BookingResponseDto?> SetDiscountAsync(int id, SetDiscountDto request, CancellationToken ct = default);

        // Only Confirmed or Cancelled bookings; stays that happened are kept as history
        Task<bool> DeleteAsync(int id, CancellationToken ct = default);
    }
}
