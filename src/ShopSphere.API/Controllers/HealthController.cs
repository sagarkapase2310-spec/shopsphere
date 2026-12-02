using Microsoft.AspNetCore.Mvc;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.API.Controllers;

// A small test controller.
// React calls GET /api/health to check that the API and database are working.
[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly AppDbContext _dbContext;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<HealthController> _logger;

    public HealthController(AppDbContext dbContext, IWebHostEnvironment environment, ILogger<HealthController> logger)
    {
        _dbContext = dbContext;
        _environment = environment;
        _logger = logger;
    }

    // GET /api/health
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        bool databaseOk = await _dbContext.Database.CanConnectAsync();

        _logger.LogInformation("Health check called. Database connected: {DatabaseOk}", databaseOk);

        return Ok(new
        {
            status = "API is running",
            database = databaseOk ? "Connected" : "Not connected",
            environment = _environment.EnvironmentName,
            serverTimeUtc = DateTime.UtcNow
        });
    }

    // GET /api/health/error
    // Only for testing the ExceptionMiddleware. It throws an error on purpose.
    [HttpGet("error")]
    public IActionResult ThrowError()
    {
        throw new Exception("This is a test error from HealthController.");
    }
}
