using HMS.Modules.Master_Objects.Customer_Objects;
using HMS.Modules.Master_Objects.Customer_Objects.DTOs;
using HMS.Modules.Security_Objects;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HMS.Services
{
    public class CustomerService : ICustomerService
    {
        private readonly IDbContextService _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly ILoggerService<CustomerService> _logger;

        public CustomerService(
            IDbContextService db,
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            ILoggerService<CustomerService> logger)
        {
            _db = db;
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
        }

        // Customers with their login (for Username)
        private IQueryable<CustomerModel> Customers => _db.Customers.Include(c => c.User);

        public async Task<List<CustomerResponseDto>> GetAllAsync(string? search, CancellationToken ct = default)
        {
            var query = Customers.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();
                query = query.Where(c => c.Name.Contains(s) || c.PhoneNumber.Contains(s) || (c.Email != null && c.Email.Contains(s)));
            }

            var customers = await query.OrderBy(c => c.Name).ToListAsync(ct);
            return customers.Select(c => c.ToResponse()).ToList();
        }

        public async Task<CustomerResponseDto?> GetByIdAsync(int id, CancellationToken ct = default) =>
            (await Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct))?.ToResponse();

        public async Task<CustomerResponseDto?> GetByUserIdAsync(int userId, CancellationToken ct = default) =>
            (await Customers.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == userId, ct))?.ToResponse();

        public async Task<CustomerResponseDto> CreateAsync(CreateCustomerDto request, CancellationToken ct = default)
        {
            // Customer row + login must both succeed, or neither is saved
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var customer = new CustomerModel();
            request.ApplyTo(customer);
            _db.Customers.Add(customer);
            await _db.SaveChangesAsync(ct);

            if (request.Login is not null)
            {
                customer.User = await CreateUserAsync(request.Login, customer.Email);
                customer.UserId = customer.User.Id;
                await _db.SaveChangesAsync(ct);
            }

            await tx.CommitAsync(ct);

            _logger.LogInformation($"Customer {customer.Id} created{(customer.UserId is null ? "" : $" with login '{customer.User!.UserName}'")}");
            return customer.ToResponse();
        }

        public async Task<CustomerResponseDto?> UpdateAsync(int id, CustomerRequestDto request, CancellationToken ct = default)
        {
            var customer = await Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
            return customer is null ? null : await ApplyUpdateAsync(customer, request, ct);
        }

        public async Task<CustomerResponseDto?> UpdateByUserIdAsync(int userId, CustomerRequestDto request, CancellationToken ct = default)
        {
            var customer = await Customers.FirstOrDefaultAsync(c => c.UserId == userId, ct);
            return customer is null ? null : await ApplyUpdateAsync(customer, request, ct);
        }

        public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
        {
            var customer = await Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (customer is null) return false;

            if (await _db.Bookings.AnyAsync(b => b.CustomerId == id, ct))
                throw new InvalidOperationException("Customer has bookings and can't be deleted.");

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var user = customer.User;
            _db.Customers.Remove(customer);
            await _db.SaveChangesAsync(ct);

            // A guest login without a customer record is useless; remove it too
            if (user is not null)
                ThrowIfFailed(await _userManager.DeleteAsync(user));

            await tx.CommitAsync(ct);

            _logger.LogInformation($"Customer {id} deleted{(user is null ? "" : $" with login '{user.UserName}'")}");
            return true;
        }

        public async Task<CustomerResponseDto?> CreateLoginAsync(int id, CustomerLoginDto request, CancellationToken ct = default)
        {
            var customer = await Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (customer is null) return null;
            if (customer.UserId is not null)
                throw new InvalidOperationException($"Customer already has the login '{customer.User?.UserName}'.");

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            customer.User = await CreateUserAsync(request, customer.Email);
            customer.UserId = customer.User.Id;
            await _db.SaveChangesAsync(ct);

            await tx.CommitAsync(ct);

            _logger.LogInformation($"Login '{request.Username}' created for customer {id}");
            return customer.ToResponse();
        }

        public async Task<CustomerResponseDto?> RemoveLoginAsync(int id, CancellationToken ct = default)
        {
            var customer = await Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (customer is null) return null;
            if (customer.User is null)
                throw new InvalidOperationException("Customer has no login.");

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var user = customer.User;
            customer.UserId = null;
            customer.User = null;
            await _db.SaveChangesAsync(ct);
            ThrowIfFailed(await _userManager.DeleteAsync(user)); // their tokens stop working too

            await tx.CommitAsync(ct);

            _logger.LogInformation($"Login '{user.UserName}' removed from customer {id}");
            return customer.ToResponse();
        }

        private async Task<CustomerResponseDto> ApplyUpdateAsync(CustomerModel customer, CustomerRequestDto request, CancellationToken ct)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            request.ApplyTo(customer);
            await _db.SaveChangesAsync(ct);

            // Keep the login's email in step with the customer's.
            // UpdateAsync (not SetEmailAsync) so the security stamp isn't rotated and the customer stays logged in.
            if (customer.User is not null && customer.User.Email != customer.Email)
            {
                customer.User.Email = customer.Email;
                ThrowIfFailed(await _userManager.UpdateAsync(customer.User));
            }

            await tx.CommitAsync(ct);

            _logger.LogInformation($"Customer {customer.Id} updated");
            return customer.ToResponse();
        }

        // Creates an Identity user in the Customer role (caller saves the link and commits)
        private async Task<ApplicationUser> CreateUserAsync(CustomerLoginDto login, string? email)
        {
            if (!await _roleManager.RoleExistsAsync(Roles.Customer))
                throw new Exception($"The '{Roles.Customer}' role is missing. Restart the app so the seeder creates it.");

            var user = new ApplicationUser { UserName = login.Username.Trim(), Email = email };

            // Hashes the password and checks Identity's password/username rules (e.g. duplicate username)
            ThrowIfFailed(await _userManager.CreateAsync(user, login.Password));
            ThrowIfFailed(await _userManager.AddToRoleAsync(user, Roles.Customer));
            return user;
        }

        private static void ThrowIfFailed(IdentityResult result)
        {
            if (!result.Succeeded)
                throw new ArgumentException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
