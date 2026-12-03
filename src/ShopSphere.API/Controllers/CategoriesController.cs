using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.API.Authorization;
using ShopSphere.Application.DTOs.Catalog;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.API.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController : ControllerBase
{
    private readonly ICategoryService _categoryService;
    private readonly IValidator<CategoryRequest> _validator;

    public CategoriesController(ICategoryService categoryService, IValidator<CategoryRequest> validator)
    {
        _categoryService = categoryService;
        _validator = validator;
    }

    // GET /api/categories           -> everyone, only active categories (cached)
    [HttpGet]
    public async Task<IActionResult> GetActive()
    {
        var categories = await _categoryService.GetAllAsync(includeInactive: false);
        return Ok(categories);
    }

    // GET /api/categories/manage    -> admins, all categories
    [HttpGet("manage")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> GetAllForAdmin()
    {
        var categories = await _categoryService.GetAllAsync(includeInactive: true);
        return Ok(categories);
    }

    // POST /api/categories
    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Create(CategoryRequest request)
    {
        // 1. FluentValidation rules
        var validation = await _validator.ValidateAsync(request);
        if (!validation.IsValid)
        {
            return BadRequest(new { message = "Validation failed.", errors = validation.Errors.Select(e => e.ErrorMessage) });
        }

        // 2. Business rules + save
        var result = await _categoryService.CreateAsync(request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors.First(), errors = result.Errors });
        }

        return StatusCode(StatusCodes.Status201Created, result.Data);
    }

    // PUT /api/categories/5
    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Update(int id, CategoryRequest request)
    {
        var validation = await _validator.ValidateAsync(request);
        if (!validation.IsValid)
        {
            return BadRequest(new { message = "Validation failed.", errors = validation.Errors.Select(e => e.ErrorMessage) });
        }

        var result = await _categoryService.UpdateAsync(id, request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors.First(), errors = result.Errors });
        }

        return Ok(result.Data);
    }
}
