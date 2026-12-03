using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Users;

namespace ShopSphere.Application.Interfaces;

public interface IUserService
{
    Task<ServiceResult<UserProfileDto>> GetProfileAsync(int userId);

    Task<ServiceResult<UserProfileDto>> UpdateProfileAsync(int userId, UpdateProfileRequest request);

    Task<ServiceResult> ChangePasswordAsync(int userId, ChangePasswordRequest request);

    // ----- Super Admin only -----
    Task<PagedResult<UserProfileDto>> GetAllUsersAsync(string? search, int page, int pageSize);

    Task<ServiceResult<UserProfileDto>> ChangeRoleAsync(int userId, string role);
}
