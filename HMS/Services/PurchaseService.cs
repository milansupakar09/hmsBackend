using System.Globalization;
using HMS.Modules.Purchase_Objects;
using HMS.Modules.Purchase_Objects.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HMS.Services
{
    public class PurchaseService : IPurchaseService
    {
        private readonly IDbContextService _db;
        private readonly InvoiceSettings _hotel;
        private readonly TimeProvider _time;
        private readonly ILoggerService<PurchaseService> _logger;

        public PurchaseService(IDbContextService db, IOptions<InvoiceSettings> hotel, TimeProvider time, ILoggerService<PurchaseService> logger)
        {
            _db = db;
            _hotel = hotel.Value;
            _time = time;
            _logger = logger;
        }

        private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

        // ---------- Suppliers ----------

        public async Task<List<SupplierResponseDto>> GetSuppliersAsync(string? search, CancellationToken ct = default)
        {
            var q = _db.Suppliers.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(s => s.Name.Contains(search) || (s.Gstin != null && s.Gstin.Contains(search)));
            return (await q.OrderBy(s => s.Name).ToListAsync(ct)).Select(s => s.ToResponse()).ToList();
        }

        public async Task<SupplierResponseDto?> GetSupplierAsync(int id, CancellationToken ct = default) =>
            (await _db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct))?.ToResponse();

        public async Task<SupplierResponseDto> CreateSupplierAsync(SupplierRequestDto request, CancellationToken ct = default)
        {
            await ValidateSupplierAsync(request, null, ct);
            var s = new SupplierModel();
            request.ApplyTo(s);
            _db.Suppliers.Add(s);
            await _db.SaveChangesAsync(ct);
            return s.ToResponse();
        }

        public async Task<SupplierResponseDto?> UpdateSupplierAsync(int id, SupplierRequestDto request, CancellationToken ct = default)
        {
            var s = await _db.Suppliers.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (s is null) return null;
            await ValidateSupplierAsync(request, id, ct);
            request.ApplyTo(s);   // existing bills keep the GSTIN/state they were recorded with
            await _db.SaveChangesAsync(ct);
            return s.ToResponse();
        }

        public async Task<bool> DeleteSupplierAsync(int id, CancellationToken ct = default)
        {
            var s = await _db.Suppliers.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (s is null) return false;
            if (await _db.PurchaseBills.AnyAsync(b => b.SupplierId == id, ct))
                throw new InvalidOperationException("Supplier has purchase bills and can't be deleted. Set IsActive to false instead.");
            _db.Suppliers.Remove(s);
            await _db.SaveChangesAsync(ct);
            return true;
        }

        private async Task ValidateSupplierAsync(SupplierRequestDto r, int? id, CancellationToken ct)
        {
            if (!string.IsNullOrWhiteSpace(r.Gstin))
            {
                if (!r.Gstin.StartsWith(r.StateCode))
                    throw new ArgumentException("StateCode must match the first 2 digits of the GSTIN.");
                if (await _db.Suppliers.AnyAsync(s => s.Gstin == r.Gstin && s.Id != id, ct))
                    throw new InvalidOperationException($"A supplier with GSTIN {r.Gstin} already exists.");
            }
        }

        // ---------- Bills ----------

        private IQueryable<PurchaseBillModel> Bills => _db.PurchaseBills.Include(b => b.Supplier).Include(b => b.Lines);

        public async Task<List<PurchaseBillResponseDto>> GetBillsAsync(PurchaseQuery q, CancellationToken ct = default)
        {
            var query = Bills.AsNoTracking();
            if (q.SupplierId is not null) query = query.Where(b => b.SupplierId == q.SupplierId);
            if (q.From is not null) query = query.Where(b => b.BillDate >= q.From);
            if (q.To is not null) query = query.Where(b => b.BillDate <= q.To);
            if (q.Claimed is true) query = query.Where(b => b.ItcClaimMonth != null);
            if (q.Claimed is false) query = query.Where(b => b.ItcClaimMonth == null);
            if (q.Unpaid is true) query = query.Where(b => b.PaidDate == null);
            if (q.Unpaid is false) query = query.Where(b => b.PaidDate != null);

            var today = Today;
            return (await query.OrderByDescending(b => b.BillDate).ThenBy(b => b.Id).ToListAsync(ct))
                .Select(b => b.ToResponse(today)).ToList();
        }

        public async Task<PurchaseBillResponseDto?> GetBillAsync(int id, CancellationToken ct = default) =>
            (await Bills.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct))?.ToResponse(Today);

        public async Task<PurchaseBillResponseDto> CreateBillAsync(PurchaseBillRequestDto request, int? userId, CancellationToken ct = default)
        {
            var bill = new PurchaseBillModel { CreatedByUserId = userId };
            await FillAsync(bill, request, null, ct);
            _db.PurchaseBills.Add(bill);
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation($"Purchase bill {bill.BillNumber} from supplier {bill.SupplierId} recorded: taxable {bill.TaxableAmount:0.00}, GST {bill.IgstAmount + bill.CgstAmount + bill.SgstAmount:0.00}");
            return bill.ToResponse(Today);
        }

        public async Task<PurchaseBillResponseDto?> UpdateBillAsync(int id, PurchaseBillRequestDto request, CancellationToken ct = default)
        {
            var bill = await Bills.FirstOrDefaultAsync(b => b.Id == id, ct);
            if (bill is null) return null;
            if (bill.ItcClaimMonth is not null)
                throw new InvalidOperationException($"ITC on this bill is claimed in {bill.ItcClaimMonth:yyyy-MM}. Un-claim it first (if that return isn't filed yet).");

            bill.Lines.Clear();
            await FillAsync(bill, request, id, ct);
            await _db.SaveChangesAsync(ct);
            return bill.ToResponse(Today);
        }

        public async Task<bool> DeleteBillAsync(int id, CancellationToken ct = default)
        {
            var bill = await _db.PurchaseBills.FirstOrDefaultAsync(b => b.Id == id, ct);
            if (bill is null) return false;
            if (bill.ItcClaimMonth is not null)
                throw new InvalidOperationException($"ITC on this bill is claimed in {bill.ItcClaimMonth:yyyy-MM}. Un-claim it first (if that return isn't filed yet).");
            _db.PurchaseBills.Remove(bill);
            await _db.SaveChangesAsync(ct);
            return true;
        }

        public async Task<PurchaseBillResponseDto?> ClaimItcAsync(int id, string? claimMonth, CancellationToken ct = default)
        {
            var bill = await Bills.FirstOrDefaultAsync(b => b.Id == id, ct);
            if (bill is null) return null;

            if (claimMonth is null)
            {
                bill.ItcClaimMonth = null;
            }
            else
            {
                if (bill.SupplierGstin is null || bill.IgstAmount + bill.CgstAmount + bill.SgstAmount == 0)
                    throw new InvalidOperationException("This bill has no GST from a registered supplier, so there's no ITC to claim.");

                var month = DateOnly.ParseExact(claimMonth + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
                var billMonth = new DateOnly(bill.BillDate.Year, bill.BillDate.Month, 1);
                if (month < billMonth)
                    throw new ArgumentException("ITC can't be claimed before the month of the bill.");
                if (month > new DateOnly(Today.Year, Today.Month, 1))
                    throw new ArgumentException("ITC can't be claimed in a future month.");

                // Section 16(4): last chance is the return for November after the end of the bill's financial year
                var lastMonth = new DateOnly(int.Parse(bill.FinancialYear[..4]) + 1, 11, 1);
                if (month > lastMonth)
                    throw new InvalidOperationException($"The time limit for ITC on {bill.FinancialYear} bills was the {lastMonth:MMM yyyy} return (section 16(4)).");

                bill.ItcClaimMonth = month;
            }

            await _db.SaveChangesAsync(ct);
            _logger.LogInformation($"Purchase bill {id}: ITC {(claimMonth is null ? "un-claimed" : "claimed in " + claimMonth)}");
            return bill.ToResponse(Today);
        }

        public async Task<PurchaseBillResponseDto?> SetPaidAsync(int id, DateOnly? paidDate, CancellationToken ct = default)
        {
            var bill = await Bills.FirstOrDefaultAsync(b => b.Id == id, ct);
            if (bill is null) return null;
            if (paidDate is not null && (paidDate < bill.BillDate || paidDate > Today))
                throw new ArgumentException("PaidDate must be between the bill date and today.");
            bill.PaidDate = paidDate;
            await _db.SaveChangesAsync(ct);
            return bill.ToResponse(Today);
        }

        // Validates the request and fills the bill + lines, working out IGST or CGST/SGST
        private async Task FillAsync(PurchaseBillModel bill, PurchaseBillRequestDto r, int? billId, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(_hotel.StateCode))
                throw new InvalidOperationException("Set Invoice:StateCode in appsettings first (needed to tell IGST from CGST/SGST).");

            var supplier = await _db.Suppliers.FirstOrDefaultAsync(s => s.Id == r.SupplierId, ct)
                           ?? throw new ArgumentException($"Supplier {r.SupplierId} does not exist.");
            if (!supplier.IsActive) throw new ArgumentException($"Supplier {supplier.Name} is inactive.");

            var date = r.BillDate ?? throw new ArgumentException("BillDate is required.");
            if (date > Today) throw new ArgumentException("BillDate can't be in the future.");
            if (r.PaidDate is not null && (r.PaidDate < date || r.PaidDate > Today))
                throw new ArgumentException("PaidDate must be between the bill date and today.");
            if (r.Lines.Count == 0) throw new ArgumentException("A bill needs at least one line.");

            var fy = InvoiceService.FinancialYear(date);
            var number = r.BillNumber.Trim();
            if (await _db.PurchaseBills.AnyAsync(b => b.SupplierId == supplier.Id && b.FinancialYear == fy && b.BillNumber == number && b.Id != billId, ct))
                throw new InvalidOperationException($"Bill {number} from {supplier.Name} is already recorded for {fy}.");

            var registered = !string.IsNullOrEmpty(supplier.Gstin);
            var interState = supplier.StateCode != _hotel.StateCode.Trim();

            bill.SupplierId = supplier.Id;
            bill.Supplier = supplier;
            bill.BillNumber = number;
            bill.BillDate = date;
            bill.FinancialYear = fy;
            bill.SupplierGstin = supplier.Gstin;
            bill.IsInterState = interState;
            bill.PaidDate = r.PaidDate;
            bill.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();

            foreach (var l in r.Lines)
            {
                var taxable = l.TaxableAmount ?? throw new ArgumentException("TaxableAmount is required on every line.");
                if (decimal.Round(taxable, 2) != taxable) throw new ArgumentException("Amounts can have at most 2 decimal places.");
                if (!registered && l.GstRatePercent > 0)
                    throw new ArgumentException($"{supplier.Name} has no GSTIN, so its bill can't carry GST (reverse charge isn't supported).");

                var tax = Money(taxable * l.GstRatePercent / 100);
                if (l.TaxAmount is decimal printed)
                {
                    if (Math.Abs(printed - tax) > 1)
                        throw new ArgumentException($"TaxAmount {printed:0.00} on '{l.Description}' is more than Rs 1 away from {l.GstRatePercent:0.##}% of {taxable:0.00} ({tax:0.00}).");
                    tax = printed;   // ITC must match the supplier's bill exactly
                }

                var half = Money(tax / 2);
                bill.Lines.Add(new PurchaseLineModel
                {
                    Description = l.Description.Trim(),
                    HsnSac = l.HsnSac,
                    Category = l.Category,
                    Usage = l.Usage,
                    TaxableAmount = taxable,
                    GstRatePercent = l.GstRatePercent,
                    IgstAmount = interState ? tax : 0,
                    CgstAmount = interState ? 0 : half,
                    SgstAmount = interState ? 0 : tax - half
                });
            }

            bill.TaxableAmount = bill.Lines.Sum(x => x.TaxableAmount);
            bill.IgstAmount = bill.Lines.Sum(x => x.IgstAmount);
            bill.CgstAmount = bill.Lines.Sum(x => x.CgstAmount);
            bill.SgstAmount = bill.Lines.Sum(x => x.SgstAmount);
            bill.TotalAmount = bill.TaxableAmount + bill.IgstAmount + bill.CgstAmount + bill.SgstAmount;
        }

        private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    }
}
