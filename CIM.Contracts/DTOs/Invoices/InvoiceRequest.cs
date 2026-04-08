namespace CIM.Contracts.DTOs.Invoices;

public class InvoiceRequest
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; }
    public DateTime InvoiceDate { get; set; }
    public int Terms { get; set; }
    public List<InvoiceLineRequest> Lines { get; set; } = new List<InvoiceLineRequest>();
}
