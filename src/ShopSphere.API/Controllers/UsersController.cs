using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.API.Extensions;
using ShopSphere.Application.DTOs.Users;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.API.Controllers;

// Profile of the logged-in user. Any role can use these APIs.
[ApiController]
[Route("api/users")]
[Authorize]   // must be logged in (valid JWT)
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    // GET /api/users/me
    [HttpGet("me")]
    public async Task<IActionResult> GetMe()
    {
        var result = await _userService.GetProfileAsync(User.GetUserId());
        if (!result.Succeeded)
        {
            return NotFound(new { message = result.Errors.First() });
        }

        return Ok(result.Data);
    }

    // PUT /api/users/me
    [HttpPut("me")]
    public async Task<IActionResult> UpdateMe(UpdateProfileRequest request)
    {
        var result = await _userService.UpdateProfileAsync(User.GetUserId(), request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = "Update failed.", errors = result.Errors });
        }

        return Ok(result.Data);
    }

    // PUT /api/users/me/password
    [HttpPut("me/password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var result = await _userService.ChangePasswordAsync(User.GetUserId(), request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = "Password change failed.", errors = result.Errors });
        }

        return Ok(new { message = "Password changed." });
    }
}
