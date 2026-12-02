using Microsoft.AspNetCore.Identity;

namespace ShopSphere.Infrastructure.Identity;

// Our user table.
// IdentityUser<int> already has: Id, Email, UserName, PasswordHash, PhoneNumber, etc.
// We only add our extra columns.
// (It lives in Infrastructure because it depends on the ASP.NET Core Identity package.)
public class ApplicationUser : IdentityUser<int>
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
