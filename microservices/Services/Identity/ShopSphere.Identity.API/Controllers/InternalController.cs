using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ShopSphere.Identity;

// INTERNAL APIs: only for other services (service-to-service HTTP calls).
// The gateway does NOT send /api/internal/... to us, so the browser can never call these.
[ApiController]
[Route("api/internal")]
public class InternalController : ControllerBase
{
    private readonly AuthDbContext _dbContext;

    public InternalController(AuthDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // GET /api/internal/customer-count     (used by the admin dashboard in the Order service)
    [HttpGet("customer-count")]
    public async Task<IActionResult> GetCustomerCount()
    {
        int count = await (
            from userRole in _dbContext.UserRoles
            join role in _dbContext.Roles on userRole.RoleId equals role.Id
            where role.Name == Roles.Customer
            select userRole.UserId).CountAsync();

        return Ok(new { count });
    }
}
