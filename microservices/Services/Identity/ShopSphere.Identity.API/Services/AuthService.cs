using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ShopSphere.Identity;

public class AuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AuthDbContext _dbContext;
    private readonly TokenService _tokenService;
    private readonly AppUrlSettings _appUrlSettings;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        AuthDbContext dbContext,
        TokenService tokenService,
        IOptions<AppUrlSettings> appUrlOptions,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _tokenService = tokenService;
        _appUrlSettings = appUrlOptions.Value;
        _logger = logger;
    }

    // ---------------- REGISTER ----------------
    public async Task<ServiceResult<AuthResult>> RegisterAsync(RegisterRequest request)
    {
        var existingUser = await _userManager.FindByEmailAsync(request.Email);
        if (existingUser != null)
        {
            return ServiceResult<AuthResult>.Failure("This email is already registered.");
        }

        var user = new ApplicationUser
        {
            FirstName = request.FirstName,
            LastName = request.LastName,
            Email = request.Email,
            UserName = request.Email
        };

        // One transaction: user + role + "user registered" event are saved together, or nothing is saved.
        // (UserManager uses the same AuthDbContext, so it is part of this transaction.)
        using var transaction = await _dbContext.Database.BeginTransactionAsync();

        // CreateAsync hashes the password and checks the password strength rules.
        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            return ServiceResult<AuthResult>.Failure(GetErrors(createResult));
        }

        // Every new user who registers is a Customer.
        await _userManager.AddToRoleAsync(user, Roles.Customer);

        // MICROSERVICES: we do not send the welcome email here.
        // We only say "a user registered" (an event). The Notification service decides what to do with it.
        _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.UserRegistered, new UserRegisteredEvent
        {
            UserId = user.Id,
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName
        }));
        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation("New customer registered: {Email}", user.Email);

        // Log the user in straight away.
        var authResult = await CreateTokensAsync(user);
        return ServiceResult<AuthResult>.Success(authResult);
    }

    // ---------------- LOGIN ----------------
    public async Task<ServiceResult<AuthResult>> LoginAsync(LoginRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);

        // Same message for "no user" and "wrong password", so nobody can guess which emails exist.
        if (user == null || !await _userManager.CheckPasswordAsync(user, request.Password))
        {
            _logger.LogWarning("Failed login for {Email}", request.Email);
            return ServiceResult<AuthResult>.Failure("Invalid email or password.");
        }

        var authResult = await CreateTokensAsync(user);
        return ServiceResult<AuthResult>.Success(authResult);
    }

    // ---------------- REFRESH (token rotation) ----------------
    public async Task<ServiceResult<AuthResult>> RefreshAsync(string refreshToken)
    {
        string tokenHash = _tokenService.HashToken(refreshToken);

        var storedToken = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash);

        if (storedToken == null)
        {
            return ServiceResult<AuthResult>.Failure("Invalid refresh token.");
        }

        if (storedToken.IsRevoked)
        {
            // Someone tried to use an old (already used) token.
            _logger.LogWarning("Revoked refresh token was used again. UserId: {UserId}", storedToken.UserId);
            return ServiceResult<AuthResult>.Failure("Refresh token is no longer valid.");
        }

        if (storedToken.IsExpired)
        {
            return ServiceResult<AuthResult>.Failure("Refresh token has expired. Please log in again.");
        }

        var user = await _userManager.FindByIdAsync(storedToken.UserId.ToString());
        if (user == null)
        {
            return ServiceResult<AuthResult>.Failure("User not found.");
        }

        // Rotation: create a NEW refresh token and mark the old one as used.
        var authResult = await CreateTokensAsync(user, oldToken: storedToken);
        return ServiceResult<AuthResult>.Success(authResult);
    }

    // ---------------- LOGOUT ----------------
    public async Task LogoutAsync(string refreshToken)
    {
        string tokenHash = _tokenService.HashToken(refreshToken);

        var storedToken = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash);

        if (storedToken != null && storedToken.IsActive)
        {
            storedToken.RevokedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
        }
    }

    // ---------------- FORGOT PASSWORD ----------------
    public async Task ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);

        // If the email does not exist we do nothing, but we do NOT tell the caller.
        if (user == null)
        {
            return;
        }

        string resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);

        string link = $"{_appUrlSettings.FrontendBaseUrl}/reset-password" +
                      $"?email={Uri.EscapeDataString(user.Email!)}" +
                      $"&token={Uri.EscapeDataString(resetToken)}";

        // MICROSERVICES: publish an event (through the outbox). The Notification service sends the email.
        _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.PasswordResetRequested, new PasswordResetRequestedEvent
        {
            UserId = user.Id,
            Email = user.Email!,
            FirstName = user.FirstName,
            ResetLink = link
        }));
        await _dbContext.SaveChangesAsync();
    }

    // ---------------- RESET PASSWORD ----------------
    public async Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null)
        {
            return ServiceResult.Failure("Invalid reset request.");
        }

        var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            return ServiceResult.Failure(GetErrors(result));
        }

        // Password changed -> log the user out everywhere.
        await RevokeAllTokensAsync(user.Id);

        return ServiceResult.Success();
    }

    // ---------------- HELPER METHODS ----------------

    // Creates a new access token + refresh token and saves the refresh token hash.
    private async Task<AuthResult> CreateTokensAsync(ApplicationUser user, RefreshToken? oldToken = null)
    {
        var roles = await _userManager.GetRolesAsync(user);

        var (accessToken, accessExpiresAt) = _tokenService.CreateAccessToken(user, roles);

        string newRefreshToken = _tokenService.CreateRefreshToken();
        string newRefreshTokenHash = _tokenService.HashToken(newRefreshToken);
        DateTime refreshExpiresAt = _tokenService.GetRefreshTokenExpiry();

        _dbContext.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newRefreshTokenHash,
            ExpiresAt = refreshExpiresAt
        });

        // Rotation: the old token can never be used again.
        if (oldToken != null)
        {
            oldToken.RevokedAt = DateTime.UtcNow;
            oldToken.ReplacedByTokenHash = newRefreshTokenHash;
        }

        await _dbContext.SaveChangesAsync();

        return new AuthResult
        {
            AccessToken = accessToken,
            AccessTokenExpiresAt = accessExpiresAt,
            RefreshToken = newRefreshToken,
            RefreshTokenExpiresAt = refreshExpiresAt,
            User = new UserProfileDto
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FirstName = user.FirstName,
                LastName = user.LastName,
                PhoneNumber = user.PhoneNumber,
                Roles = roles.ToList()
            }
        };
    }

    private async Task RevokeAllTokensAsync(int userId)
    {
        var activeTokens = await _dbContext.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync();

        foreach (var token in activeTokens)
        {
            token.RevokedAt = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync();
    }

    private static string[] GetErrors(IdentityResult result)
    {
        return result.Errors.Select(e => e.Description).ToArray();
    }
}
