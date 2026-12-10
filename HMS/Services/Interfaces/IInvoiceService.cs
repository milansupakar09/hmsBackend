using HMS.Modules.Transaction_Objects.DTOs;

namespace HMS.Services
{
    // Who an invoice is billed to. BookingId/CustomerId are null for walk-in restaurant guests.
    public record InvoiceParty(int? BookingId, int? CustomerId, string Name, string? CompanyName, string? Address, string? Phone, string? Gstin);

    // Errors: InvalidOperationException -> 409 (booking not checked out, hotel details missing).
    public interface IInvoiceService
    {
        // True when hotel name, state and GSTIN are set in appsettings
        bool IsConfigured { get; }

        // Issues the ROOM invoice for a checked-out booking, or returns the one already issued.
        // Returns null when the booking doesn't exist.
        Task<InvoiceResponseDto?> GenerateAsync(int bookingId, CancellationToken ct = default);

        // Bills every charge not yet invoiced: one invoice per charge type (restaurant, damage, ...).
        // Returns the invoices issued now (empty if nothing was pending); null when the booking doesn't exist.
        Task<List<InvoiceResponseDto>?> GenerateChargeInvoicesAsync(int bookingId, CancellationToken ct = default);

        // A restaurant bill paid on the spot by a walk-in (no booking). Lines must be saved; joins the caller's transaction.
        Task<InvoiceResponseDto> IssueWalkInChargeInvoiceAsync(InvoiceParty party, List<Modules.Transaction_Objects.ChargeModel> lines, string context, CancellationToken ct = default);

        // customerId set = only if it belongs to that customer
        Task<InvoiceResponseDto?> GetByIdAsync(int id, int? customerId = null, CancellationToken ct = default);

        // The ROOM invoice of a booking
        Task<InvoiceResponseDto?> GetByBookingAsync(int bookingId, int? customerId = null, CancellationToken ct = default);

        // Room + charge invoices of a booking
        Task<List<InvoiceResponseDto>> GetAllForBookingAsync(int bookingId, int? customerId = null, CancellationToken ct = default);

        Task<InvoiceReportDto> GetReportAsync(InvoiceQuery query, CancellationToken ct = default);
    }
}
