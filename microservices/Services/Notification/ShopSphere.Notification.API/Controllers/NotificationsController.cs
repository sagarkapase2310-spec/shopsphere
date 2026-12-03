using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ShopSphere.Notifications;

// Admin page "Notifications" (same URLs as in the monolith, the gateway sends them here).
[ApiController]
[Route("api/admin/notifications")]
[Authorize(Policy = Policies.AdminOnly)]
public class NotificationsController : ControllerBase
{
    private readonly NotificationService _notificationService;

    public NotificationsController(NotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    // GET /api/admin/notifications?status=Failed&page=1
    [HttpGet]
    public async Task<IActionResult> GetNotifications(string? status, int page = 1, int pageSize = 20)
    {
        var result = await _notificationService.GetNotificationsAsync(status, page, pageSize);
        return Ok(result);
    }

    // POST /api/admin/notifications/5/resend
    [HttpPost("{id:int}/resend")]
    public async Task<IActionResult> Resend(int id)
    {
        var result = await _notificationService.ResendAsync(id);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(new { message = "Email sent." });
    }
}
