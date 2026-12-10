using HMS.Modules.Transaction_Objects.DTOs;

namespace HMS.Services
{
    // Errors: ArgumentException -> 400 (bad amount), InvalidOperationException -> 409 (would change the GST slab).
    public interface IDebitNoteService
    {
        // null = no invoice with this id
        Task<DebitNoteIssuedDto?> IssueAsync(int invoiceId, IssueDebitNoteDto request, int? userId, CancellationToken ct = default);

        // customerId set = only if it belongs to that customer
        Task<DebitNoteResponseDto?> GetByIdAsync(int id, int? customerId = null, CancellationToken ct = default);

        Task<List<DebitNoteResponseDto>> GetForInvoiceAsync(int invoiceId, CancellationToken ct = default);

        Task<List<DebitNoteResponseDto>> GetForBookingAsync(int bookingId, int? customerId = null, CancellationToken ct = default);
    }
}
