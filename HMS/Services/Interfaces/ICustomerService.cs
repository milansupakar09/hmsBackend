using HMS.Modules.Master_Objects.Customer_Objects.DTOs;

namespace HMS.Services
{
    // Errors: InvalidOperationException -> 409, ArgumentException -> 400.
    // Methods returning null / false mean "no customer with this id".
    public interface ICustomerService
    {
        // search matches name, phone or email
        Task<List<CustomerResponseDto>> GetAllAsync(string? search, CancellationToken ct = default);

        Task<CustomerResponseDto?> GetByIdAsync(int id, CancellationToken ct = default);

        // The customer record linked to a login (for api/customers/me)
        Task<CustomerResponseDto?> GetByUserIdAsync(int userId, CancellationToken ct = default);

        // Creates the customer and, when request.Login is set, their login, all-or-nothing
        Task<CustomerResponseDto> CreateAsync(CreateCustomerDto request, CancellationToken ct = default);

        Task<CustomerResponseDto?> UpdateAsync(int id, CustomerRequestDto request, CancellationToken ct = default);

        Task<CustomerResponseDto?> UpdateByUserIdAsync(int userId, CustomerRequestDto request, CancellationToken ct = default);

        // Deletes the customer and their login, if any
        Task<bool> DeleteAsync(int id, CancellationToken ct = default);

        // Gives an existing customer (e.g. a walk-in) a login
        Task<CustomerResponseDto?> CreateLoginAsync(int id, CustomerLoginDto request, CancellationToken ct = default);

        // Deletes the customer's login but keeps the customer record
        Task<CustomerResponseDto?> RemoveLoginAsync(int id, CancellationToken ct = default);
    }
}
