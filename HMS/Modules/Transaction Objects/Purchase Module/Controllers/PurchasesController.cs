using HMS.Modules.Purchase_Objects.DTOs;
using HMS.Modules.Security_Objects;
using HMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    [ApiController]
    [Route("api")]
    [Authorize]
    public class PurchasesController : ControllerBase
    {
        private readonly IPurchaseService _purchases;

        public PurchasesController(IPurchaseService purchases)
        {
            _purchases = purchases;
        }

        // ---------- Suppliers ----------

        // GET api/suppliers?search=
        [HttpGet("suppliers")]
        [HasPermission(Permissions.Purchases.View)]
        public async Task<ActionResult<List<SupplierResponseDto>>> GetSuppliers([FromQuery] string? search, CancellationToken ct) =>
            Ok(await _purchases.GetSuppliersAsync(search, ct));

        [HttpGet("suppliers/{id:int}")]
        [HasPermission(Permissions.Purchases.View)]
        public async Task<ActionResult<SupplierResponseDto>> GetSupplier(int id, CancellationToken ct) =>
            await _purchases.GetSupplierAsync(id, ct) is { } s ? Ok(s) : NotFound();

        [HttpPost("suppliers")]
        [HasPermission(Permissions.Purchases.Manage)]
        public Task<ActionResult<SupplierResponseDto>> CreateSupplier(SupplierRequestDto request, CancellationToken ct) =>
            Run<SupplierResponseDto>(async () =>
            {
                var s = await _purchases.CreateSupplierAsync(request, ct);
                return CreatedAtAction(nameof(GetSupplier), new { id = s.Id }, s);
            });

        [HttpPut("suppliers/{id:int}")]
        [HasPermission(Permissions.Purchases.Manage)]
        public Task<ActionResult<SupplierResponseDto>> UpdateSupplier(int id, SupplierRequestDto request, CancellationToken ct) =>
            Run<SupplierResponseDto>(async () => await _purchases.UpdateSupplierAsync(id, request, ct) is { } s ? Ok(s) : NotFound());

        [HttpDelete("suppliers/{id:int}")]
        [HasPermission(Permissions.Purchases.Manage)]
        public Task<ActionResult<bool>> DeleteSupplier(int id, CancellationToken ct) =>
            Run<bool>(async () => await _purchases.DeleteSupplierAsync(id, ct) ? NoContent() : NotFound());

        // ---------- Purchase bills ----------

        // GET api/purchases?supplierId=&from=&to=&claimed=false&unpaid=true
        [HttpGet("purchases")]
        [HasPermission(Permissions.Purchases.View)]
        public async Task<ActionResult<List<PurchaseBillResponseDto>>> GetBills([FromQuery] PurchaseQuery query, CancellationToken ct) =>
            Ok(await _purchases.GetBillsAsync(query, ct));

        [HttpGet("purchases/{id:int}")]
        [HasPermission(Permissions.Purchases.View)]
        public async Task<ActionResult<PurchaseBillResponseDto>> GetBill(int id, CancellationToken ct) =>
            await _purchases.GetBillAsync(id, ct) is { } b ? Ok(b) : NotFound();

        // POST api/purchases
        //   { "supplierId": 1, "billNumber": "TX/2026/881", "billDate": "2026-12-01",
        //     "lines": [ { "description": "Electricity Nov", "hsnSac": "996912", "category": 1, "usage": 2,
        //                  "taxableAmount": 50000, "gstRatePercent": 18 } ] }
        [HttpPost("purchases")]
        [HasPermission(Permissions.Purchases.Manage)]
        public Task<ActionResult<PurchaseBillResponseDto>> CreateBill(PurchaseBillRequestDto request, CancellationToken ct) =>
            Run<PurchaseBillResponseDto>(async () =>
            {
                var b = await _purchases.CreateBillAsync(request, CurrentUserId(), ct);
                return CreatedAtAction(nameof(GetBill), new { id = b.Id }, b);
            });

        [HttpPut("purchases/{id:int}")]
        [HasPermission(Permissions.Purchases.Manage)]
        public Task<ActionResult<PurchaseBillResponseDto>> UpdateBill(int id, PurchaseBillRequestDto request, CancellationToken ct) =>
            Run<PurchaseBillResponseDto>(async () => await _purchases.UpdateBillAsync(id, request, ct) is { } b ? Ok(b) : NotFound());

        [HttpDelete("purchases/{id:int}")]
        [HasPermission(Permissions.Purchases.Manage)]
        public Task<ActionResult<bool>> DeleteBill(int id, CancellationToken ct) =>
            Run<bool>(async () => await _purchases.DeleteBillAsync(id, ct) ? NoContent() : NotFound());

        // PUT api/purchases/5/itc  { "claimMonth": "2026-12" }  -> after checking the bill is in GSTR-2B
        [HttpPut("purchases/{id:int}/itc")]
        [HasPermission(Permissions.Purchases.Manage)]
        public Task<ActionResult<PurchaseBillResponseDto>> ClaimItc(int id, ClaimItcDto request, CancellationToken ct) =>
            Run<PurchaseBillResponseDto>(async () => await _purchases.ClaimItcAsync(id, request.ClaimMonth, ct) is { } b ? Ok(b) : NotFound());

        // PUT api/purchases/5/payment  { "paidDate": "2026-12-15" }
        [HttpPut("purchases/{id:int}/payment")]
        [HasPermission(Permissions.Purchases.Manage)]
        public Task<ActionResult<PurchaseBillResponseDto>> SetPaid(int id, PurchasePaymentDto request, CancellationToken ct) =>
            Run<PurchaseBillResponseDto>(async () => await _purchases.SetPaidAsync(id, request.PaidDate, ct) is { } b ? Ok(b) : NotFound());

        // ---------- Helpers ----------

        private int? CurrentUserId() =>
            int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var id) ? id : null;

        private async Task<ActionResult<T>> Run<T>(Func<Task<ActionResult<T>>> action)
        {
            try
            {
                return await action();
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }
    }
}
