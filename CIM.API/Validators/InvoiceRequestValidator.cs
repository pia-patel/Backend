using CIM.Contracts.DTOs.Invoices;
using FluentValidation;

namespace CIM.API.Validators;


public class InvoiceRequestValidator : AbstractValidator<InvoiceRequest>
{
    public InvoiceRequestValidator()
    {
        RuleFor(x => x.CustomerId)
            .GreaterThan(0)
            .WithMessage("Customer ID must be greater than 0.");

        RuleFor(x => x.InvoiceDate)
            .NotEmpty()
            .WithMessage("Invoice date is required.")
            .LessThanOrEqualTo(DateTime.UtcNow.AddDays(1))
            .WithMessage("Invoice date cannot be in the future.");

        RuleFor(x => x.Terms)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Terms must be at least 1 day.")
            .LessThanOrEqualTo(365)
            .WithMessage("Terms cannot exceed 365 days.");

        RuleFor(x => x.Lines)
            .NotEmpty()
            .WithMessage("At least one invoice line item is required.")
            .Must(lines => lines != null && lines.Count > 0)
            .WithMessage("Invoice must contain at least one line item.");

        RuleForEach(x => x.Lines)
            .SetValidator(new InvoiceLineRequestValidator());
    }
}
