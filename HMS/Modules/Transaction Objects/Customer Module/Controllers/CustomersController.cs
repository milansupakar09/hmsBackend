using HMS.Modules.Master_Objects.Customer_Objects.DTOs;
using HMS.Modules.Security_Objects;
using HMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    [ApiController]
    [Route("api/customers")]
    [Authorize]
    public class CustomersController : ControllerBase
    {
        private readonly ICustomerService _service;

        public CustomersController(ICustomerService service)
        {
            _service = service;
        }

        // ---------- Staff endpoints ----------

        // GET api/customers?search=9876
        [HttpGet]
        [HasPermission(Permissions.Customers.View)]
        public async Task<ActionResult<List<CustomerResponseDto>>> GetAll([FromQuery] string? search, CancellationToken ct) =>
            Ok(await _service.GetAllAsync(search, ct));

        // GET api/customers/5
        [HttpGet("{id:int}")]
        [HasPermission(Permissions.Customers.View)]
        public async Task<ActionResult<CustomerResponseDto>> GetById(int id, CancellationToken ct)
        {
            var customer = await _service.GetByIdAsync(id, ct);
            return customer is null ? NotFound() : Ok(customer);
        }

        // POST api/customers  (include "login": { "username", "password" } to also create a login)
        [HttpPost]
        [HasPermission(Permissions.Customers.Create)]
        public Task<ActionResult<CustomerResponseDto>> Create(CreateCustomerDto request, CancellationToken ct) =>
            Run(async () =>
            {
                var customer = await _service.CreateAsync(request, ct);
                return CreatedAtAction(nameof(GetById), new { id = customer.Id }, customer);
            });

        // PUT api/customers/5
        [HttpPut("{id:int}")]
        [HasPermission(Permissions.Customers.Update)]
        public Task<ActionResult<CustomerResponseDto>> Update(int id, CustomerRequestDto request, CancellationToken ct) =>
            Run(async () => Found(await _service.UpdateAsync(id, request, ct)));

        // DELETE api/customers/5  (also deletes the customer's login; refused if they have bookings)
        [HttpDelete("{id:int}")]
        [HasPermission(Permissions.Customers.Delete)]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            try
            {
                return await _service.DeleteAsync(id, ct) ? NoContent() : NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message }); // customer has bookings
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        // POST api/customers/5/login  -> give an existing customer a login
        [HttpPost("{id:int}/login")]
        [HasPermission(Permissions.Customers.Create)]
        public Task<ActionResult<CustomerResponseDto>> CreateLogin(int id, CustomerLoginDto request, CancellationToken ct) =>
            Run(async () => Found(await _service.CreateLoginAsync(id, request, ct)));

        // DELETE api/customers/5/login  -> remove the login, keep the customer
        [HttpDelete("{id:int}/login")]
        [HasPermission(Permissions.Customers.Update)]
        public Task<ActionResult<CustomerResponseDto>> RemoveLogin(int id, CancellationToken ct) =>
            Run(async () => Found(await _service.RemoveLoginAsync(id, ct)));

        // ---------- Signed-in customer's own record ----------

        // GET api/customers/me
        [HttpGet("me")]
        public async Task<ActionResult<CustomerResponseDto>> GetMe(CancellationToken ct)
        {
            if (CurrentUserId() is not int userId) return Unauthorized();
            var customer = await _service.GetByUserIdAsync(userId, ct);
            return customer is null ? NotFound(new { Message = "This login is not linked to a customer." }) : Ok(customer);
        }

        // PUT api/customers/me  -> customer updates their own contact details
        [HttpPut("me")]
        public Task<ActionResult<CustomerResponseDto>> UpdateMe(CustomerRequestDto request, CancellationToken ct) =>
            Run(async () =>
            {
                if (CurrentUserId() is not int userId) return Unauthorized();
                var customer = await _service.UpdateByUserIdAsync(userId, request, ct);
                return customer is null ? NotFound(new { Message = "This login is not linked to a customer." }) : Ok(customer);
            });

        // ---------- Helpers ----------

        private int? CurrentUserId() =>
            int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var id) ? id : null;

        private ActionResult<CustomerResponseDto> Found(CustomerResponseDto? customer) =>
            customer is null ? NotFound() : Ok(customer);

        // Turns service exceptions into HTTP answers
        private async Task<ActionResult<CustomerResponseDto>> Run(Func<Task<ActionResult<CustomerResponseDto>>> action)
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
