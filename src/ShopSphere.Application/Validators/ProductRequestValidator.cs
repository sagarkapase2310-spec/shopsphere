using FluentValidation;
using ShopSphere.Application.DTOs.Catalog;

namespace ShopSphere.Application.Validators;

// FluentValidation: the rules for a product, written in one place.
public class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    public ProductRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Product name is required.")
            .MaximumLength(200).WithMessage("Product name can have at most 200 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(2000).WithMessage("Description can have at most 2000 characters.");

        // SKU: only capital letters, numbers and "-". Example: MOB-SAM-001
        RuleFor(x => x.Sku)
            .NotEmpty().WithMessage("SKU is required.")
            .MaximumLength(50).WithMessage("SKU can have at most 50 characters.")
            .Matches("^[A-Z0-9-]+$").WithMessage("SKU can have only capital letters, numbers and '-'.");

        RuleFor(x => x.Price)
            .GreaterThan(0).WithMessage("Price must be more than 0.")
            .LessThanOrEqualTo(10_000_000).WithMessage("Price is too high.");

        RuleFor(x => x.StockQuantity)
            .GreaterThanOrEqualTo(0).WithMessage("Stock cannot be less than 0.");

        RuleFor(x => x.CategoryId)
            .GreaterThan(0).WithMessage("Please choose a category.");
    }
}
