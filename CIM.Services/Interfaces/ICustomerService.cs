using CIM.Contracts.DTOs.Customers;

namespace CIM.Services.Interfaces;

public interface ICustomerService
{
    Task<CustomerListResponse> GetCustomersAsync(
        int page,
        int pageSize,
        string sortBy,
        string sortDir,
        string? search);

    Task<CustomerResponse?> GetCustomerByIdAsync(int id);

    Task<CustomerResponse> CreateCustomerAsync(CustomerRequest request);

    Task<CustomerResponse?> UpdateCustomerAsync(int id, CustomerRequest request);

    Task<bool> DeleteCustomerAsync(int id);
}
