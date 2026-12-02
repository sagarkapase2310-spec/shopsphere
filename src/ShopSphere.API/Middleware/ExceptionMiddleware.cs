using Microsoft.AspNetCore.Mvc;

namespace ShopSphere.API.Middleware;

// This middleware catches every error that is not handled anywhere else.
// Instead of a stack trace, the user gets a clean JSON error (ProblemDetails).
public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger, IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            // Go to the next step (controller, etc.)
            await _next(context);
        }
        catch (Exception ex)
        {
            // 1. Write the full error in the log file.
            _logger.LogError(ex, "Unhandled error on {Method} {Path}", context.Request.Method, context.Request.Path);

            // 2. Send a clean JSON answer to the caller.
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Something went wrong on the server.",
                Instance = context.Request.Path
            };

            // Show the real message only on the developer machine.
            if (_environment.IsDevelopment())
            {
                problem.Detail = ex.Message;
            }

            problem.Extensions["traceId"] = context.TraceIdentifier;

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(problem);
        }
    }
}
