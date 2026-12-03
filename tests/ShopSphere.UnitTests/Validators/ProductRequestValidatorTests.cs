using ShopSphere.Application.DTOs.Catalog;
using ShopSphere.Application.Validators;

namespace ShopSphere.UnitTests.Validators;

// Scenario 4: invalid product data is rejected with clear messages.
public class ProductRequestValidatorTests
{
    private readonly ProductRequestValidator _validator = new();

    private static ProductRequest ValidProduct()
    {
        return new ProductRequest { Name = "Galaxy A55", Sku = "MOB-SAM-A55", Price = 32999, StockQuantity = 5, CategoryId = 1 };
    }

    [Fact]
    public void Valid_product_has_no_errors()
    {
        var result = _validator.Validate(ValidProduct());

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Empty_name_is_rejected()
    {
        var product = ValidProduct();
        product.Name = "";

        var result = _validator.Validate(product);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage == "Product name is required.");
    }

    // [Theory] = the same test with different values.
    [Theory]
    [InlineData("mob-sam-a55")]   // small letters
    [InlineData("MOB SAM")]       // space
    [InlineData("MOB_SAM")]       // underscore
    public void Bad_sku_format_is_rejected(string sku)
    {
        var product = ValidProduct();
        product.Sku = sku;

        var result = _validator.Validate(product);

        Assert.Contains(result.Errors, e => e.PropertyName == "Sku");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Price_must_be_more_than_zero(decimal price)
    {
        var product = ValidProduct();
        product.Price = price;

        var result = _validator.Validate(product);

        Assert.Contains(result.Errors, e => e.ErrorMessage == "Price must be more than 0.");
    }

    [Fact]
    public void Negative_stock_and_missing_category_are_rejected()
    {
        var product = ValidProduct();
        product.StockQuantity = -1;
        product.CategoryId = 0;

        var result = _validator.Validate(product);

        Assert.Contains(result.Errors, e => e.PropertyName == "StockQuantity");
        Assert.Contains(result.Errors, e => e.ErrorMessage == "Please choose a category.");
    }
}
