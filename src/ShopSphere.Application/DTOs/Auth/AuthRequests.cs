using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Application.DTOs.Auth;

// The data the React app sends to the auth APIs.
// [Required], [EmailAddress] etc. are checked automatically by [ApiController].
// If a rule fails, the API returns 400 Bad Request before our code even runs.

public class RegisterRequest
{
    [Required, MaxLength(50)]
    public string FirstName { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    // Strength rules (upper case, digit, symbol...) are checked by ASP.NET Core Identity.
    [Required]
    public string Password { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

public class ForgotPasswordRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    // The token that was sent in the reset email link.
    [Required]
    public string Token { get; set; } = string.Empty;

    [Required]
    public string NewPassword { get; set; } = string.Empty;
}
