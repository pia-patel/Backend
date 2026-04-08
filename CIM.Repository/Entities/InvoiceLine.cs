namespace CIM.Repository.Entities;

public class InvoiceLine
{
    public int LineId { get; set; }

    public int InvoiceId { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal LineTotal { get; set; }
}
