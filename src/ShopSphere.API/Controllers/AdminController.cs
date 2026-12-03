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
    private readonly INotificationService _notificationService;

    public AdminController(IUserService userService, INotificationService notificationService)
    {
        _userService = userService;
        _notificationService = notificationService;
    }

    // GET /api/admin/ping
    // A simple test to check that admin access works.
    [HttpGet("ping")]
    public IActionResult Ping()
    {
        return Ok(new { message = $"Hello {User.Identity?.Name}, you have admin access." });
    }

    // GET /api/admin/users?search=ravi&page=1        (Super Admin only)
    [HttpGet("users")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    public async Task<IActionResult> GetUsers(string? search, int page = 1, int pageSize = 20)
    {
        var users = await _userService.GetAllUsersAsync(search, page, pageSize);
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

    // ================= Notifications =================

    // GET /api/admin/notifications?status=Failed&page=1
    [HttpGet("notifications")]
    public async Task<IActionResult> GetNotifications(string? status, int page = 1, int pageSize = 20)
    {
        var result = await _notificationService.GetNotificationsAsync(status, page, pageSize);
        return Ok(result);
    }

    // POST /api/admin/notifications/5/resend
    [HttpPost("notifications/{id:int}/resend")]
    public async Task<IActionResult> ResendNotification(int id)
    {
        var result = await _notificationService.ResendAsync(id);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(new { message = "Email put in the queue again." });
    }

    // ================= Hangfire dashboard access =================

    // POST /api/admin/hangfire-access
    // Copies the admin's JWT into a short HttpOnly cookie that is sent only to /hangfire.
    // Then the React app opens http://localhost:5031/hangfire in a new tab.
    [HttpPost("hangfire-access")]
    public IActionResult GetHangfireAccess()
    {
        string authHeader = Request.Headers.Authorization.ToString();
        string token = authHeader.StartsWith("Bearer ") ? authHeader.Substring("Bearer ".Length) : string.Empty;

        Response.Cookies.Append(HangfireDashboardAuthFilter.CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/hangfire",
            Expires = DateTimeOffset.UtcNow.AddMinutes(15)   // same as the access token
        });

        return Ok(new { url = "/hangfire" });
    }
}
