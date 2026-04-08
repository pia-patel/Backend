namespace CIM.Contracts.DTOs.Invoices;
public class InvoiceResponse
{
    public int Id { get; set; }

    public string InvoiceNumber { get; set; } = string.Empty;

    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public DateTime InvoiceDate { get; set; }

    public DateTime DueDate { get; set; }

    public int Terms { get; set; }

    public decimal TotalAmount { get; set; }

    public List<InvoiceLineResponse> Lines { get; set; } = new List<InvoiceLineResponse>();

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public class InvoiceLineResponse
{
    public int LineId { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal LineTotal { get; set; }
}
