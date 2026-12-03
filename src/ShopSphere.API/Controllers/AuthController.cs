using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopSphere.API.Extensions;
using ShopSphere.Application.DTOs.Auth;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.API.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    // Name of the cookie that holds the refresh token.
    private const string RefreshTokenCookieName = "refreshToken";

    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    // POST /api/auth/register
    [HttpPost("register")]
    [EnableRateLimiting(PerformanceExtensions.AuthRateLimitPolicy)]   // max 10 per minute per IP
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var result = await _authService.RegisterAsync(request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = "Registration failed.", errors = result.Errors });
        }

        return Ok(BuildResponse(result.Data!));
    }

    // POST /api/auth/login
    [HttpPost("login")]
    [EnableRateLimiting(PerformanceExtensions.AuthRateLimitPolicy)]   // max 10 per minute per IP
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var result = await _authService.LoginAsync(request);
        if (!result.Succeeded)
        {
            return Unauthorized(new { message = result.Errors.First() });
        }

        return Ok(BuildResponse(result.Data!));
    }

    // POST /api/auth/refresh
    // No body. The refresh token comes from the HttpOnly cookie.
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh()
    {
        string? refreshToken = Request.Cookies[RefreshTokenCookieName];
        if (string.IsNullOrEmpty(refreshToken))
        {
            return Unauthorized(new { message = "No refresh token." });
        }

        var result = await _authService.RefreshAsync(refreshToken);
        if (!result.Succeeded)
        {
            DeleteRefreshTokenCookie();
            return Unauthorized(new { message = result.Errors.First() });
        }

        return Ok(BuildResponse(result.Data!));
    }

    // POST /api/auth/logout
    // Revokes the refresh token in the database and deletes the cookie.
    // It works even if the access token has already expired.
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        string? refreshToken = Request.Cookies[RefreshTokenCookieName];
        if (!string.IsNullOrEmpty(refreshToken))
        {
            await _authService.LogoutAsync(refreshToken);
        }

        DeleteRefreshTokenCookie();
        return NoContent();
    }

    // POST /api/auth/forgot-password
    // Always returns the same answer, so nobody can find out which emails are registered.
    [HttpPost("forgot-password")]
    [EnableRateLimiting(PerformanceExtensions.AuthRateLimitPolicy)]   // max 10 per minute per IP
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
    {
        await _authService.ForgotPasswordAsync(request);
        return Ok(new { message = "If this email is registered, a reset link has been sent." });
    }

    // POST /api/auth/reset-password
    [HttpPost("reset-password")]
    [EnableRateLimiting(PerformanceExtensions.AuthRateLimitPolicy)]   // max 10 per minute per IP
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var result = await _authService.ResetPasswordAsync(request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = "Password reset failed.", errors = result.Errors });
        }

        return Ok(new { message = "Password has been reset. Please log in." });
    }

    // ---------------- helpers ----------------

    // Puts the refresh token in the cookie and returns the JSON body (without the refresh token).
    private AuthResponse BuildResponse(AuthResult authResult)
    {
        Response.Cookies.Append(RefreshTokenCookieName, authResult.RefreshToken, new CookieOptions
        {
            HttpOnly = true,                       // JavaScript cannot read it (safe from XSS)
            Secure = Request.IsHttps,              // only over HTTPS when we use HTTPS
            SameSite = SameSiteMode.Strict,        // not sent from other websites (safe from CSRF)
            Expires = authResult.RefreshTokenExpiresAt,
            Path = "/api/auth"                     // only sent to the auth APIs
        });

        return new AuthResponse
        {
            AccessToken = authResult.AccessToken,
            AccessTokenExpiresAt = authResult.AccessTokenExpiresAt,
            User = authResult.User
        };
    }

    private void DeleteRefreshTokenCookie()
    {
        Response.Cookies.Delete(RefreshTokenCookieName, new CookieOptions { Path = "/api/auth" });
    }
}
