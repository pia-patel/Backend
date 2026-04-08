using CIM.Contracts.DTOs.Customers;
using CIM.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CIM.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CustomersController : ControllerBase
{
    private readonly ICustomerService _customerService;
    private readonly ILogger<CustomersController> _logger;

    public CustomersController(ICustomerService customerService, ILogger<CustomersController> logger)
    {
        _customerService = customerService ?? throw new ArgumentNullException(nameof(customerService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    
    [HttpGet]
    [ProducesResponseType(typeof(CustomerListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetCustomers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string sortBy = "Name",
        [FromQuery] string sortDir = "asc",
        [FromQuery] string? search = null)
    {
        try
        {
            _logger.LogInformation("Retrieving customers: Page={Page}, PageSize={PageSize}, SortBy={SortBy}, SortDir={SortDir}, Search={Search}", 
                page, pageSize, sortBy, sortDir, search);

            var result = await _customerService.GetCustomersAsync(page, pageSize, sortBy, sortDir, search);

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving customers");
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while retrieving customers" });
        }
    }

  [HttpGet("{id}")]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetCustomerById(int id)
    {
        try
        {
            if (id <= 0)
            {
                _logger.LogWarning("Invalid customer ID: {Id}", id);
                return BadRequest(new { error = "Customer ID must be greater than 0" });
            }

            _logger.LogInformation("Retrieving customer with ID: {CustomerId}", id);

            var customer = await _customerService.GetCustomerByIdAsync(id);

            if (customer == null)
            {
                _logger.LogWarning("Customer not found: {CustomerId}", id);
                return NotFound(new { error = $"Customer with ID {id} not found" });
            }

            return Ok(customer);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving customer with ID: {CustomerId}", id);
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while retrieving the customer" });
        }
    }

    
    [HttpPost]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateCustomer([FromBody] CustomerRequest request)
    {
        try
        {
            if (request == null)
            {
                _logger.LogWarning("CreateCustomer called with null request");
                return BadRequest(new { error = "Request body is required" });
            }

            _logger.LogInformation("Creating new customer with email: {Email}", request.Email);

            var customer = await _customerService.CreateCustomerAsync(request);

            _logger.LogInformation("Customer created successfully with ID: {CustomerId}", customer.Id);

            return CreatedAtAction(nameof(GetCustomerById), new { id = customer.Id }, customer);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Customer creation failed: {Message}", ex.Message);
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error creating customer");
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while creating the customer" });
        }
    }

   
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateCustomer(int id, [FromBody] CustomerRequest request)
    {
        try
        {
            if (id <= 0)
            {
                _logger.LogWarning("Invalid customer ID: {Id}", id);
                return BadRequest(new { error = "Customer ID must be greater than 0" });
            }

            if (request == null)
            {
                _logger.LogWarning("UpdateCustomer called with null request");
                return BadRequest(new { error = "Request body is required" });
            }

            _logger.LogInformation("Updating customer with ID: {CustomerId}", id);

            var customer = await _customerService.UpdateCustomerAsync(id, request);

            if (customer == null)
            {
                _logger.LogWarning("Customer not found for update: {CustomerId}", id);
                return NotFound(new { error = $"Customer with ID {id} not found" });
            }

            _logger.LogInformation("Customer updated successfully: {CustomerId}", id);

            return Ok(customer);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Customer update failed: {Message}", ex.Message);
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error updating customer with ID: {CustomerId}", id);
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while updating the customer" });
        }
    }

    
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteCustomer(int id)
    {
        try
        {
            if (id <= 0)
            {
                _logger.LogWarning("Invalid customer ID for deletion: {Id}", id);
                return BadRequest(new { error = "Customer ID must be greater than 0" });
            }

            _logger.LogInformation("Soft-deleting customer with ID: {CustomerId}", id);

            var success = await _customerService.DeleteCustomerAsync(id);

            if (!success)
            {
                _logger.LogWarning("Customer not found for deletion: {CustomerId}", id);
                return NotFound(new { error = $"Customer with ID {id} not found" });
            }

            _logger.LogInformation("Customer soft-deleted successfully: {CustomerId}", id);

            return Ok(new { message = "Customer deleted successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error deleting customer with ID: {CustomerId}", id);
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while deleting the customer" });
        }
    }
}
