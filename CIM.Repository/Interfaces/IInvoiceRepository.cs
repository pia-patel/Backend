using CIM.Repository.Entities;

namespace CIM.Repository.Interfaces;

public interface IInvoiceRepository
{
    Task<(List<Invoice> Invoices, int TotalCount)> GetInvoicesAsync(
         int page,
         int pageSize,
         string sortBy,
         string sortDir,
         string? search);
    Task<Invoice?> GetInvoiceByIdAsync(int id);
    Task<Invoice> CreateInvoiceAsync(Invoice invoice);
    Task<bool> UpdateInvoiceAsync(Invoice invoice);

    Task<bool> SoftDeleteInvoiceAsync(int id);
     Task<string> GenerateInvoiceNumberAsync();

}

