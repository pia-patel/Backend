using CIM.Contracts.DTOs.Invoices;
using CIM.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CIM.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class InvoicesController : ControllerBase
{
    private readonly IInvoiceService _invoiceService;
    private readonly ILogger<InvoicesController> _logger;

    public InvoicesController(IInvoiceService invoiceService, ILogger<InvoicesController> logger)
    {
        _invoiceService = invoiceService ?? throw new ArgumentNullException(nameof(invoiceService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

   
    [HttpGet]
    [ProducesResponseType(typeof(InvoiceListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetInvoices(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string sortBy = "InvoiceNumber",
        [FromQuery] string sortDir = "DESC",
        [FromQuery] string? search = null)
    {
        try
        {
            if (page < 1)
            {
                _logger.LogWarning("Invalid page number: {Page}", page);
                return BadRequest(new { error = "Page number must be at least 1" });
            }

            if (pageSize < 1 || pageSize > 100)
            {
                _logger.LogWarning("Invalid page size: {PageSize}", pageSize);
                return BadRequest(new { error = "Page size must be between 1 and 100" });
            }

            _logger.LogInformation("Retrieving invoices: Page={Page}, PageSize={PageSize}, SortBy={SortBy}, SortDir={SortDir}, Search={Search}", 
                page, pageSize, sortBy, sortDir, search);

            var result = await _invoiceService.GetInvoicesAsync(page, pageSize, sortBy, sortDir, search);

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving invoices");
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while retrieving invoices" });
        }
    }

   
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetInvoiceById(int id)
    {
        try
        {
            if (id <= 0)
            {
                _logger.LogWarning("Invalid invoice ID: {Id}", id);
                return BadRequest(new { error = "Invoice ID must be greater than 0" });
            }

            _logger.LogInformation("Retrieving invoice with ID: {InvoiceId}", id);

            var invoice = await _invoiceService.GetInvoiceByIdAsync(id);

            if (invoice == null)
            {
                _logger.LogWarning("Invoice not found: {InvoiceId}", id);
                return NotFound(new { error = $"Invoice with ID {id} not found" });
            }

            return Ok(invoice);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving invoice with ID: {InvoiceId}", id);
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while retrieving the invoice" });
        }
    }

    
    [HttpPost]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateInvoice([FromBody] InvoiceRequest request)
    {
        try
        {
            if (request == null)
            {
                _logger.LogWarning("CreateInvoice called with null request");
                return BadRequest(new { error = "Request body is required" });
            }

            _logger.LogInformation("Creating new invoice for customer ID: {CustomerId}", request.CustomerId);

            var invoice = await _invoiceService.CreateInvoiceAsync(request);

            _logger.LogInformation("Invoice created successfully with ID: {InvoiceId}, Number: {InvoiceNumber}", 
                invoice.Id, invoice.InvoiceNumber);

            return CreatedAtAction(nameof(GetInvoiceById), new { id = invoice.Id }, invoice);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invoice creation failed: {Message}", ex.Message);
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error creating invoice");
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while creating the invoice" });
        }
    }

    
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateInvoice(int id, [FromBody] InvoiceRequest request)
    {
        try
        {
            if (id <= 0)
            {
                _logger.LogWarning("Invalid invoice ID: {Id}", id);
                return BadRequest(new { error = "Invoice ID must be greater than 0" });
            }

            if (request == null)
            {
                _logger.LogWarning("UpdateInvoice called with null request");
                return BadRequest(new { error = "Request body is required" });
            }

            _logger.LogInformation("Updating invoice with ID: {InvoiceId}", id);

            var invoice = await _invoiceService.UpdateInvoiceAsync(id, request);

            if (invoice == null)
            {
                _logger.LogWarning("Invoice not found for update: {InvoiceId}", id);
                return NotFound(new { error = $"Invoice with ID {id} not found" });
            }

            _logger.LogInformation("Invoice updated successfully: {InvoiceId}", id);

            return Ok(invoice);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invoice update failed: {Message}", ex.Message);
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error updating invoice with ID: {InvoiceId}", id);
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while updating the invoice" });
        }
    }

   
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteInvoice(int id)
    {
        try
        {
            if (id <= 0)
            {
                _logger.LogWarning("Invalid invoice ID for deletion: {Id}", id);
                return BadRequest(new { error = "Invoice ID must be greater than 0" });
            }

            _logger.LogInformation("Soft-deleting invoice with ID: {InvoiceId}", id);

            var success = await _invoiceService.DeleteInvoiceAsync(id);

            if (!success)
            {
                _logger.LogWarning("Invoice not found for deletion: {InvoiceId}", id);
                return NotFound(new { error = $"Invoice with ID {id} not found" });
            }

            _logger.LogInformation("Invoice soft-deleted successfully: {InvoiceId}", id);

            return Ok(new { message = "Invoice deleted successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error deleting invoice with ID: {InvoiceId}", id);
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while deleting the invoice" });
        }
    }

    
    [HttpGet("~/api/customers/dropdown")]
    [ProducesResponseType(typeof(List<CustomerDropdownItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetCustomerDropdown()
    {
        try
        {
            _logger.LogInformation("Retrieving customer dropdown list");

            var customers = await _invoiceService.GetCustomerDropdownAsync();

            return Ok(customers);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving customer dropdown list");
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred while retrieving the customer list" });
        }
    }
}
