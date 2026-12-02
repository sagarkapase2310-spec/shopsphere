using ShopSphere.Domain.Common;

namespace ShopSphere.Domain.Entities;

// One row = one refresh token given to a user.
// We never save the real token, only its SHA-256 hash.
public class RefreshToken : BaseEntity
{
    public int UserId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }

    // Filled when the token is used (rotated) or when the user logs out.
    public DateTime? RevokedAt { get; set; }

    // When a token is rotated, we keep the hash of the new token that replaced it.
    public string? ReplacedByTokenHash { get; set; }

    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;

    public bool IsRevoked => RevokedAt != null;

    public bool IsActive => !IsExpired && !IsRevoked;
}
