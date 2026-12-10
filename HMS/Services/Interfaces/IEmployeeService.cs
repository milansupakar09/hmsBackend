using EmployeeManagement.Model;

namespace EmployeeManagement.Interfaces
{
    public interface IEmployeeService
    {
        Task<List<EmployeeModel>> GetAllAsync(CancellationToken ct = default);

        Task<EmployeeModel?> GetByIdAsync(int id, CancellationToken ct = default);

        Task<EmployeeModel> CreateAsync(EmployeeRequest request, CancellationToken ct = default);

        // Returns null when no employee has this id.
        Task<EmployeeModel?> UpdateAsync(int id, EmployeeRequest request, CancellationToken ct = default);

        // Returns false when no employee has this id.
        Task<bool> DeleteAsync(int id, CancellationToken ct = default);
    }
}
