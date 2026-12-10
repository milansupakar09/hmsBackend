using HMS.Modules.Purchase_Objects.DTOs;

namespace HMS.Services
{
    // Errors: ArgumentException -> 400, InvalidOperationException -> 409. null / false = not found.
    public interface IPurchaseService
    {
        Task<List<SupplierResponseDto>> GetSuppliersAsync(string? search, CancellationToken ct = default);
        Task<SupplierResponseDto?> GetSupplierAsync(int id, CancellationToken ct = default);
        Task<SupplierResponseDto> CreateSupplierAsync(SupplierRequestDto request, CancellationToken ct = default);
        Task<SupplierResponseDto?> UpdateSupplierAsync(int id, SupplierRequestDto request, CancellationToken ct = default);
        Task<bool> DeleteSupplierAsync(int id, CancellationToken ct = default);   // refused if it has bills

        Task<List<PurchaseBillResponseDto>> GetBillsAsync(PurchaseQuery query, CancellationToken ct = default);
        Task<PurchaseBillResponseDto?> GetBillAsync(int id, CancellationToken ct = default);
        Task<PurchaseBillResponseDto> CreateBillAsync(PurchaseBillRequestDto request, int? userId, CancellationToken ct = default);
        Task<PurchaseBillResponseDto?> UpdateBillAsync(int id, PurchaseBillRequestDto request, CancellationToken ct = default); // not once ITC is claimed
        Task<bool> DeleteBillAsync(int id, CancellationToken ct = default);                                                  // not once ITC is claimed

        // Claim the ITC in a month (after the bill shows in GSTR-2B), or un-claim (null)
        Task<PurchaseBillResponseDto?> ClaimItcAsync(int id, string? claimMonth, CancellationToken ct = default);

        Task<PurchaseBillResponseDto?> SetPaidAsync(int id, DateOnly? paidDate, CancellationToken ct = default);
    }
}
