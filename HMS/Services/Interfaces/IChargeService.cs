using HMS.Modules.Transaction_Objects.DTOs;

namespace HMS.Services
{
    // Errors: ArgumentException -> 400, InvalidOperationException -> 409.
    public interface IChargeService
    {
        IReadOnlyList<ChargeTypeDto> GetTypes();

        // null = no booking (for this customer, when customerId is given)
        Task<List<ChargeResponseDto>?> GetForBookingAsync(int bookingId, int? customerId = null, CancellationToken ct = default);

        // Only while checked in, or after check-out (e.g. damage found later). null = no booking.
        Task<ChargePostedDto?> AddAsync(int bookingId, PostChargeDto request, int? userId, CancellationToken ct = default);

        // Only charges not yet invoiced. null = no such charge on this booking.
        Task<ChargePostedDto?> DeleteAsync(int bookingId, int chargeId, CancellationToken ct = default);
    }
}
