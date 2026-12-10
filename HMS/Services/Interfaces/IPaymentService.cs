using HMS.Modules.Transaction_Objects.DTOs;

namespace HMS.Services
{
    // Errors: ArgumentException -> 400, InvalidOperationException -> 409.
    // null = no booking with this id (for this customer, when customerId is given).
    public interface IPaymentService
    {
        Task<BookingBillDto?> GetBillAsync(int bookingId, int? customerId = null, CancellationToken ct = default);

        // Money in. Can't exceed what's still owed.
        Task<BookingBillDto?> RecordPaymentAsync(int bookingId, RecordPaymentDto request, int? recordedByUserId, CancellationToken ct = default);

        // Money back. Can't exceed what has been paid.
        Task<BookingBillDto?> RecordRefundAsync(int bookingId, RecordPaymentDto request, int? recordedByUserId, CancellationToken ct = default);

        Task<PaymentReportDto> GetReportAsync(PaymentQuery query, CancellationToken ct = default);
    }
}
