using HMS.Modules.Transaction_Objects.DTOs;

namespace HMS.Services
{
    // Errors: ArgumentException -> 400 (bad amount), InvalidOperationException -> 409 (deadline passed, fully credited).
    public interface ICreditNoteService
    {
        // null = no invoice with this id
        Task<CreditNoteIssuedDto?> IssueAsync(int invoiceId, IssueCreditNoteDto request, int? userId, CancellationToken ct = default);

        // customerId set = only if it belongs to that customer
        Task<CreditNoteResponseDto?> GetByIdAsync(int id, int? customerId = null, CancellationToken ct = default);

        Task<List<CreditNoteResponseDto>> GetForInvoiceAsync(int invoiceId, CancellationToken ct = default);

        Task<List<CreditNoteResponseDto>> GetForBookingAsync(int bookingId, int? customerId = null, CancellationToken ct = default);
    }
}
