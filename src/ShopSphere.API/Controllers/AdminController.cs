using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.API.Authorization;
using ShopSphere.Application.DTOs.Users;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.API.Controllers;

// Admin-only APIs.
// A Customer calling these gets 403 Forbidden. No token at all gets 401 Unauthorized.
[ApiController]
[Route("api/admin")]
[Authorize(Policy = Policies.AdminOnly)]   // SuperAdmin or Admin
public class AdminController : ControllerBase
{
    private readonly IUserService _userService;

    public AdminController(IUserService userService)
    {
        _userService = userService;
    }

    // GET /api/admin/ping
    // A simple test to check that admin access works.
    [HttpGet("ping")]
    public IActionResult Ping()
    {
        return Ok(new { message = $"Hello {User.Identity?.Name}, you have admin access." });
    }

    // GET /api/admin/users        (Super Admin only)
    [HttpGet("users")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    public async Task<IActionResult> GetUsers()
    {
        var users = await _userService.GetAllUsersAsync();
        return Ok(users);
    }

    // PUT /api/admin/users/5/role  (Super Admin only)
    [HttpPut("users/{id:int}/role")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    public async Task<IActionResult> ChangeRole(int id, ChangeRoleRequest request)
    {
        var result = await _userService.ChangeRoleAsync(id, request.Role);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors.First() });
        }

        return Ok(result.Data);
    }
}
