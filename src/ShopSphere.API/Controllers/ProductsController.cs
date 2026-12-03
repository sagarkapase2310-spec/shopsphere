using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.API.Authorization;
using ShopSphere.Application.DTOs.Catalog;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.API.Controllers;

[ApiController]
[Route("api/products")]
public class ProductsController : ControllerBase
{
    private readonly IProductService _productService;
    private readonly IValidator<ProductRequest> _validator;

    public ProductsController(IProductService productService, IValidator<ProductRequest> validator)
    {
        _productService = productService;
        _validator = validator;
    }

    // ================= CUSTOMER (public) =================

    // GET /api/products?search=phone&categoryId=1&minPrice=1000&maxPrice=50000&sortBy=price_asc&page=1&pageSize=12
    // [FromQuery] = read the values from the URL.
    [HttpGet]
    public async Task<IActionResult> GetProducts([FromQuery] ProductQuery query)
    {
        var result = await _productService.GetProductsAsync(query, includeInactive: false);
        return Ok(result);
    }

    // GET /api/products/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var product = await _productService.GetByIdAsync(id, includeInactive: false);
        if (product == null)
        {
            return NotFound(new { message = "Product not found." });
        }

        return Ok(product);
    }

    // ================= ADMIN =================

    // GET /api/products/manage  -> same list, but also inactive products
    [HttpGet("manage")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> GetProductsForAdmin([FromQuery] ProductQuery query)
    {
        var result = await _productService.GetProductsAsync(query, includeInactive: true);
        return Ok(result);
    }

    // GET /api/products/manage/5
    [HttpGet("manage/{id:int}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> GetByIdForAdmin(int id)
    {
        var product = await _productService.GetByIdAsync(id, includeInactive: true);
        if (product == null)
        {
            return NotFound(new { message = "Product not found." });
        }

        return Ok(product);
    }

    // POST /api/products
    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Create(ProductRequest request)
    {
        // 1. FluentValidation rules (name, SKU format, price > 0 ...)
        var validation = await _validator.ValidateAsync(request);
        if (!validation.IsValid)
        {
            return BadRequest(new { message = "Validation failed.", errors = validation.Errors.Select(e => e.ErrorMessage) });
        }

        // 2. Business rules (SKU unique, category exists) + save
        var result = await _productService.CreateAsync(request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors.First(), errors = result.Errors });
        }

        return StatusCode(StatusCodes.Status201Created, result.Data);
    }

    // PUT /api/products/5
    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Update(int id, ProductRequest request)
    {
        var validation = await _validator.ValidateAsync(request);
        if (!validation.IsValid)
        {
            return BadRequest(new { message = "Validation failed.", errors = validation.Errors.Select(e => e.ErrorMessage) });
        }

        var result = await _productService.UpdateAsync(id, request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors.First(), errors = result.Errors });
        }

        return Ok(result.Data);
    }

    // DELETE /api/products/5   (soft delete)
    [HttpDelete("{id:int}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _productService.DeleteAsync(id);
        if (!result.Succeeded)
        {
            return NotFound(new { message = result.Errors.First() });
        }

        return NoContent();
    }

    // POST /api/products/5/images   (form-data with one file named "file")
    [HttpPost("{id:int}/images")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> UploadImage(int id, IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { message = "Please choose an image file." });
        }

        using var stream = file.OpenReadStream();
        var result = await _productService.AddImageAsync(id, stream, file.FileName, file.Length);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors.First(), errors = result.Errors });
        }

        return Ok(result.Data);
    }

    // DELETE /api/products/5/images/3
    [HttpDelete("{id:int}/images/{imageId:int}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> DeleteImage(int id, int imageId)
    {
        var result = await _productService.DeleteImageAsync(id, imageId);
        if (!result.Succeeded)
        {
            return NotFound(new { message = result.Errors.First() });
        }

        return Ok(result.Data);
    }

    // PUT /api/products/5/images/3/main
    [HttpPut("{id:int}/images/{imageId:int}/main")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> SetMainImage(int id, int imageId)
    {
        var result = await _productService.SetMainImageAsync(id, imageId);
        if (!result.Succeeded)
        {
            return NotFound(new { message = result.Errors.First() });
        }

        return Ok(result.Data);
    }
}
