using CIM.Contracts.DTOs.Customers;
using CIM.Repository.Entities;
using CIM.Repository.Interfaces;
using CIM.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace CIM.Services.Implementations;

public class CustomerService : ICustomerService
{
    private readonly ICustomerRepository _customerRepository;
    private readonly ILogger<CustomerService> _logger;

    public CustomerService(ICustomerRepository customerRepository, ILogger<CustomerService> logger)
    {
        _customerRepository = customerRepository ?? throw new ArgumentNullException(nameof(customerRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<CustomerListResponse> GetCustomersAsync(
        int page,
        int pageSize,
        string sortBy,
        string sortDir,
        string? search)
    {
        _logger.LogInformation("GetCustomersAsync called with Page={Page}, PageSize={PageSize}, SortBy={SortBy}, SortDir={SortDir}, Search={Search}",
            page, pageSize, sortBy, sortDir, search);

        var (customers, totalCount) = await _customerRepository.GetCustomersAsync(page, pageSize, sortBy, sortDir, search);

        _logger.LogInformation("GetCustomersAsync completed successfully - returned {CustomerCount} customers, TotalCount={TotalCount}",
            customers.Count, totalCount);

        var customerResponses = customers.Select(MapToResponse).ToList();

        return new CustomerListResponse
        {
            Data = customerResponses,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
        };
    }

    public async Task<CustomerResponse?> GetCustomerByIdAsync(int id)
    {
        _logger.LogInformation("GetCustomerByIdAsync called with CustomerId={CustomerId}", id);

        if (id <= 0)
            throw new ArgumentException("Customer ID must be greater than 0.", nameof(id));

        var customer = await _customerRepository.GetCustomerByIdAsync(id);
        
        if (customer == null)
        {
            _logger.LogWarning("Customer not found with CustomerId={CustomerId}", id);
        }
        else
        {
            _logger.LogInformation("GetCustomerByIdAsync completed successfully for CustomerId={CustomerId}", id);
        }
        
        return customer != null ? MapToResponse(customer) : null;
    }

    public async Task<CustomerResponse> CreateCustomerAsync(CustomerRequest request)
    {
        if (request == null)
            throw new ArgumentNullException(nameof(request));

        _logger.LogInformation("CreateCustomerAsync called with Email={Email}, Name={Name}", request.Email, request.Name);

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Customer name is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.Email))
            throw new ArgumentException("Customer email is required.", nameof(request));

        var customer = MapToEntity(request);

        try
        {
            var createdCustomer = await _customerRepository.CreateCustomerAsync(customer);
            
            _logger.LogInformation("Customer created successfully with CustomerId={CustomerId}, Email={Email}",
                createdCustomer.Id, request.Email);
            
            return MapToResponse(createdCustomer);
        }
        catch (PostgresException ex) when (ex.SqlState == "23505") 
        {
            _logger.LogWarning("Customer creation failed - duplicate email: {Email}", request.Email);
            throw new InvalidOperationException("Unable to create customer. The email address may already be in use.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error creating customer with Email={Email}", request.Email);
            throw;
        }
    }

    public async Task<CustomerResponse?> UpdateCustomerAsync(int id, CustomerRequest request)
    {
        if (request == null)
            throw new ArgumentNullException(nameof(request));

        if (id <= 0)
            throw new ArgumentException("Customer ID must be greater than 0.", nameof(id));

        _logger.LogInformation("UpdateCustomerAsync called with CustomerId={CustomerId}, Email={Email}", id, request.Email);

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Customer name is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.Email))
            throw new ArgumentException("Customer email is required.", nameof(request));

        var customer = MapToEntity(request);
        customer.Id = id;

        try
        {
            var result = await _customerRepository.UpdateCustomerAsync(customer);
            
            if (!result)
            {
                _logger.LogWarning("Customer not found for update: CustomerId={CustomerId}", id);
                return null; 
            }

            var updatedCustomer = await _customerRepository.GetCustomerByIdAsync(id);
            
            _logger.LogInformation("Customer updated successfully: CustomerId={CustomerId}", id);
            
            return updatedCustomer != null ? MapToResponse(updatedCustomer) : null;
        }
        catch (PostgresException ex) when (ex.SqlState == "23505") 
        {
            _logger.LogWarning("Customer update failed - duplicate email: CustomerId={CustomerId}, Email={Email}", id, request.Email);
            throw new InvalidOperationException("Unable to update customer. The email address may already be in use.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error updating customer: CustomerId={CustomerId}", id);
            throw;
        }
    }

    public async Task<bool> DeleteCustomerAsync(int id)
    {
        if (id <= 0)
            throw new ArgumentException("Customer ID must be greater than 0.", nameof(id));

        _logger.LogInformation("DeleteCustomerAsync called with CustomerId={CustomerId}", id);

        var result = await _customerRepository.SoftDeleteCustomerAsync(id);
        
        if (result)
        {
            _logger.LogInformation("Customer soft-deleted successfully: CustomerId={CustomerId}", id);
        }
        else
        {
            _logger.LogWarning("Customer not found for deletion: CustomerId={CustomerId}", id);
        }
        
        return result;
    }

    private CustomerResponse MapToResponse(Customer customer)
    {
        return new CustomerResponse
        {
            Id = customer.Id,
            Name = customer.Name,
            Address = customer.Address,
            PhoneNumber = customer.PhoneNumber,
            Email = customer.Email,
            CreatedAt = customer.CreatedAt,
            UpdatedAt = customer.UpdatedAt
        };
    }

    private Customer MapToEntity(CustomerRequest request)
    {
        return new Customer
        {
            Name = request.Name,
            Address = request.Address,
            PhoneNumber = request.PhoneNumber,
            Email = request.Email
        };
    }
}
