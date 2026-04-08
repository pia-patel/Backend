namespace CIM.Repository.Entities;

public class Invoice : BaseEntity
{
   
    public string InvoiceNumber { get; set; } = string.Empty;

    public int CustomerId { get; set; }


    public string CustomerName { get; set; } = string.Empty;

    public DateTime InvoiceDate { get; set; }

    
    public DateTime DueDate { get; set; }

    public int Terms { get; set; }

     public decimal TotalAmount { get; set; }

   public List<InvoiceLine> Lines { get; set; } = new List<InvoiceLine>();
}
