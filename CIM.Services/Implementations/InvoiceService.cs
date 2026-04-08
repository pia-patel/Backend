using CIM.Contracts.DTOs.Invoices;
using CIM.Repository.Entities;
using CIM.Repository.Interfaces;
using CIM.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace CIM.Services.Implementations;

public class InvoiceService : IInvoiceService
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly ILogger<InvoiceService> _logger;

    public InvoiceService(
        IInvoiceRepository invoiceRepository,
        ICustomerRepository customerRepository,
        ILogger<InvoiceService> logger)
    {
        _invoiceRepository = invoiceRepository ?? throw new ArgumentNullException(nameof(invoiceRepository));
        _customerRepository = customerRepository ?? throw new ArgumentNullException(nameof(customerRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<InvoiceListResponse> GetInvoicesAsync(
        int page,
        int pageSize,
        string sortBy,
        string sortDir,
        string? search)
    {
        _logger.LogInformation("GetInvoicesAsync called with Page={Page}, PageSize={PageSize}, SortBy={SortBy}, SortDir={SortDir}, Search={Search}",
            page, pageSize, sortBy, sortDir, search);

        var (invoices, totalCount) = await _invoiceRepository.GetInvoicesAsync(page, pageSize, sortBy, sortDir, search);

        _logger.LogInformation("GetInvoicesAsync completed successfully - returned {InvoiceCount} invoices, TotalCount={TotalCount}",
            invoices.Count, totalCount);

        var invoiceResponses = invoices.Select(MapToResponse).ToList();

        return new InvoiceListResponse
        {
            Data = invoiceResponses,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
        };
    }

    public async Task<InvoiceResponse?> GetInvoiceByIdAsync(int id)
    {
        _logger.LogInformation("GetInvoiceByIdAsync called with InvoiceId={InvoiceId}", id);

        if (id <= 0)
            throw new ArgumentException("Invoice ID must be greater than 0.", nameof(id));

        var invoice = await _invoiceRepository.GetInvoiceByIdAsync(id);
        
        if (invoice == null)
        {
            _logger.LogWarning("Invoice not found with InvoiceId={InvoiceId}", id);
        }
        else
        {
            _logger.LogInformation("GetInvoiceByIdAsync completed successfully for InvoiceId={InvoiceId}, InvoiceNumber={InvoiceNumber}",
                id, invoice.InvoiceNumber);
        }
        
        return invoice != null ? MapToResponse(invoice) : null;
    }

    public async Task<InvoiceResponse> CreateInvoiceAsync(InvoiceRequest request)
    {
        if (request == null)
            throw new ArgumentNullException(nameof(request));

        _logger.LogInformation("CreateInvoiceAsync called with CustomerId={CustomerId}, InvoiceDate={InvoiceDate}, Terms={Terms}, LineCount={LineCount}",
            request.CustomerId, request.InvoiceDate, request.Terms, request.Lines?.Count ?? 0);

        if (request.CustomerId <= 0)
            throw new ArgumentException("Customer ID must be greater than 0.", nameof(request));

        if (request.Terms < 1)
            throw new ArgumentException("Terms must be at least 1 day.", nameof(request));

        if (request.Lines == null || request.Lines.Count == 0)
            throw new ArgumentException("Invoice must have at least one line item.", nameof(request));

        foreach (var line in request.Lines)
        {
            if (line == null)
                throw new ArgumentException("Invoice line items cannot contain null entries.", nameof(request));

            if (string.IsNullOrWhiteSpace(line.Description))
                throw new ArgumentException("Line item Description is required and cannot be empty.", nameof(request));

            if (line.Quantity <= 0)
                throw new ArgumentException($"Line item Quantity must be greater than 0. Invalid value: {line.Quantity}", nameof(request));

            if (line.UnitPrice < 0)
                throw new ArgumentException($"Line item UnitPrice must be greater than or equal to 0. Invalid value: {line.UnitPrice}", nameof(request));
        }

        var invoiceNumber = await _invoiceRepository.GenerateInvoiceNumberAsync();
        
        _logger.LogInformation("Generated InvoiceNumber={InvoiceNumber} for new invoice", invoiceNumber);

        var dueDate = request.InvoiceDate.AddDays(request.Terms);

        var invoice = new Invoice
        {
            InvoiceNumber = invoiceNumber,
            CustomerId = request.CustomerId,
            InvoiceDate = request.InvoiceDate,
            DueDate = dueDate,
            Terms = request.Terms,
            Lines = new List<InvoiceLine>()
        };

        decimal totalAmount = 0;
        foreach (var lineRequest in request.Lines)
        {
            var lineTotal = lineRequest.Quantity * lineRequest.UnitPrice;
            totalAmount += lineTotal;

            invoice.Lines.Add(new InvoiceLine
            {
                Description = lineRequest.Description,
                Quantity = lineRequest.Quantity,
                UnitPrice = lineRequest.UnitPrice,
                LineTotal = lineTotal
            });
        }

        invoice.TotalAmount = totalAmount;

        try
        {
            var createdInvoice = await _invoiceRepository.CreateInvoiceAsync(invoice);
            
            _logger.LogInformation("Invoice created successfully with InvoiceId={InvoiceId}, InvoiceNumber={InvoiceNumber}, CustomerId={CustomerId}, TotalAmount={TotalAmount}",
                createdInvoice.Id, createdInvoice.InvoiceNumber, createdInvoice.CustomerId, createdInvoice.TotalAmount);
            
            return MapToResponse(createdInvoice);
        }
        catch (PostgresException ex) when (ex.SqlState == "23503") 
        {
            _logger.LogWarning("Invoice creation failed - customer not found: CustomerId={CustomerId}", request.CustomerId);
            throw new InvalidOperationException($"Unable to create invoice. Customer with ID {request.CustomerId} does not exist.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error creating invoice for CustomerId={CustomerId}", request.CustomerId);
            throw;
        }
    }

    public async Task<InvoiceResponse?> UpdateInvoiceAsync(int id, InvoiceRequest request)
    {
        if (request == null)
            throw new ArgumentNullException(nameof(request));

        if (id <= 0)
            throw new ArgumentException("Invoice ID must be greater than 0.", nameof(id));

        _logger.LogInformation("UpdateInvoiceAsync called with InvoiceId={InvoiceId}, CustomerId={CustomerId}, LineCount={LineCount}",
            id, request.CustomerId, request.Lines?.Count ?? 0);

        if (request.CustomerId <= 0)
            throw new ArgumentException("Customer ID must be greater than 0.", nameof(request));

        if (request.Terms < 1)
            throw new ArgumentException("Terms must be at least 1 day.", nameof(request));

        if (request.Lines == null || request.Lines.Count == 0)
            throw new ArgumentException("Invoice must have at least one line item.", nameof(request));

        foreach (var line in request.Lines)
        {
            if (line == null)
                throw new ArgumentException("Invoice line items cannot contain null entries.", nameof(request));

            if (string.IsNullOrWhiteSpace(line.Description))
                throw new ArgumentException("Line item Description is required and cannot be empty.", nameof(request));

            if (line.Quantity <= 0)
                throw new ArgumentException($"Line item Quantity must be greater than 0. Invalid value: {line.Quantity}", nameof(request));

            if (line.UnitPrice < 0)
                throw new ArgumentException($"Line item UnitPrice must be greater than or equal to 0. Invalid value: {line.UnitPrice}", nameof(request));
        }

        var existingInvoice = await _invoiceRepository.GetInvoiceByIdAsync(id);
        if (existingInvoice == null)
        {
            _logger.LogWarning("Invoice not found for update: InvoiceId={InvoiceId}", id);
            return null; 
        }

        var dueDate = request.InvoiceDate.AddDays(request.Terms);

        var invoice = new Invoice
        {
            Id = id,
            InvoiceNumber = existingInvoice.InvoiceNumber, 
            CustomerId = request.CustomerId,
            CustomerName = request.CustomerName,
            InvoiceDate = request.InvoiceDate,
            DueDate = dueDate,
            Terms = request.Terms,
            Lines = new List<InvoiceLine>()
        };

        decimal totalAmount = 0;
        foreach (var lineRequest in request.Lines)
        {
            var lineTotal = lineRequest.Quantity * lineRequest.UnitPrice;
            totalAmount += lineTotal;

            invoice.Lines.Add(new InvoiceLine
            {
                Description = lineRequest.Description,
                Quantity = lineRequest.Quantity,
                UnitPrice = lineRequest.UnitPrice,
                LineTotal = lineTotal
            });
        }

        invoice.TotalAmount = totalAmount;

        try
        {
            var result = await _invoiceRepository.UpdateInvoiceAsync(invoice);

            if (!result)
            {
                _logger.LogWarning("Invoice not found for update (race condition): InvoiceId={InvoiceId}", id);
                return null;
            }

            var updatedInvoice = await _invoiceRepository.GetInvoiceByIdAsync(id);
            
            _logger.LogInformation("Invoice updated successfully: InvoiceId={InvoiceId}, InvoiceNumber={InvoiceNumber}",
                id, invoice.InvoiceNumber);
            
            return updatedInvoice != null ? MapToResponse(updatedInvoice) : null;
        }
        catch (PostgresException ex) 
        {
            _logger.LogWarning("Invoice update failed - customer not found: InvoiceId={InvoiceId}, CustomerId={CustomerId} error ={Message}",
                id, request.CustomerId, ex.Message);
            throw new InvalidOperationException($"Unable to update invoice. Customer with ID {request.CustomerId} does not exist.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error updating invoice: InvoiceId={InvoiceId}", id);
            throw;
        }
    }

    public async Task<bool> DeleteInvoiceAsync(int id)
    {
        if (id <= 0)
            throw new ArgumentException("Invoice ID must be greater than 0.", nameof(id));

        _logger.LogInformation("DeleteInvoiceAsync called with InvoiceId={InvoiceId}", id);

        var result = await _invoiceRepository.SoftDeleteInvoiceAsync(id);
        
        if (result)
        {
            _logger.LogInformation("Invoice soft-deleted successfully: InvoiceId={InvoiceId}", id);
        }
        else
        {
            _logger.LogWarning("Invoice not found for deletion: InvoiceId={InvoiceId}", id);
        }
        
        return result;
    }

    public async Task<List<CustomerDropdownItem>> GetCustomerDropdownAsync()
    {
        _logger.LogInformation("GetCustomerDropdownAsync called");
        
        var customers = await _customerRepository.GetCustomersDropdownAsync();

        _logger.LogInformation("GetCustomerDropdownAsync completed successfully - returned {CustomerCount} customers", customers.Count);

        return customers.Select(c => new CustomerDropdownItem
        {
            Id = c.Id,
            Name = c.Name
        }).ToList();
    }

    private InvoiceResponse MapToResponse(Invoice invoice)
    {
        return new InvoiceResponse
        {
            Id = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            CustomerId = invoice.CustomerId,
            CustomerName = invoice.CustomerName,
            InvoiceDate = invoice.InvoiceDate,
            DueDate = invoice.DueDate,
            Terms = invoice.Terms,
            TotalAmount = invoice.TotalAmount,
            Lines = invoice.Lines.Select(MapLineToResponse).ToList(),
            CreatedAt = invoice.CreatedAt,
            UpdatedAt = invoice.UpdatedAt
        };
    }

    private InvoiceLineResponse MapLineToResponse(InvoiceLine line)
    {
        return new InvoiceLineResponse
        {
            LineId = line.LineId,
            Description = line.Description,
            Quantity = line.Quantity,
            UnitPrice = line.UnitPrice,
            LineTotal = line.LineTotal
        };
    }
}
