using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Auth;

namespace ShopSphere.Application.Interfaces;

// The Application layer only says WHAT we need.
// The Infrastructure layer (AuthService) says HOW it is done.
public interface IAuthService
{
    Task<ServiceResult<AuthResult>> RegisterAsync(RegisterRequest request);

    Task<ServiceResult<AuthResult>> LoginAsync(LoginRequest request);

    Task<ServiceResult<AuthResult>> RefreshAsync(string refreshToken);

    Task LogoutAsync(string refreshToken);

    Task ForgotPasswordAsync(ForgotPasswordRequest request);

    Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequest request);
}
