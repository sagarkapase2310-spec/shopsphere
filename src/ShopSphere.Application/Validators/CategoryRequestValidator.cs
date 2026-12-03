using FluentValidation;
using ShopSphere.Application.DTOs.Catalog;

namespace ShopSphere.Application.Validators;

// FluentValidation: the rules for a category, written in one place.
public class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Category name is required.")
            .MaximumLength(100).WithMessage("Category name can have at most 100 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description can have at most 500 characters.");

        RuleFor(x => x.ParentCategoryId)
            .GreaterThan(0).When(x => x.ParentCategoryId != null)
            .WithMessage("Parent category is not valid.");
    }
}
