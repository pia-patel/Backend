using CIM.Contracts.DTOs.Invoices;

namespace CIM.Services.Interfaces;

public interface IInvoiceService
{
    Task<InvoiceListResponse> GetInvoicesAsync(
        int page,
        int pageSize,
        string sortBy,
        string sortDir,
        string? search);

    Task<InvoiceResponse?> GetInvoiceByIdAsync(int id);

    Task<InvoiceResponse> CreateInvoiceAsync(InvoiceRequest request);

    Task<InvoiceResponse?> UpdateInvoiceAsync(int id, InvoiceRequest request);
    Task<bool> DeleteInvoiceAsync(int id);

    Task<List<CustomerDropdownItem>> GetCustomerDropdownAsync();
}
