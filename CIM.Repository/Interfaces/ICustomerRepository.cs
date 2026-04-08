using CIM.Repository.Entities;

namespace CIM.Repository.Interfaces;

public interface ICustomerRepository
{
    Task<(List<Customer> Customers, int TotalCount)> GetCustomersAsync(
        int page,
        int pageSize,
        string sortBy,
        string sortDir,
        string? search);
    Task<Customer?> GetCustomerByIdAsync(int id);

    Task<Customer> CreateCustomerAsync(Customer customer);

    Task<bool> UpdateCustomerAsync(Customer customer);

    Task<bool> SoftDeleteCustomerAsync(int id);

    //Task<bool> EmailExistsAsync(string email, int? excludeCustomerId = null);
    Task<List<Customer>> GetCustomersDropdownAsync();
}
