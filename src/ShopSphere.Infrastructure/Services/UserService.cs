using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Users;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Common;
using ShopSphere.Infrastructure.Identity;

namespace ShopSphere.Infrastructure.Services;

public class UserService : IUserService
{
    private readonly UserManager<ApplicationUser> _userManager;

    public UserService(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<ServiceResult<UserProfileDto>> GetProfileAsync(int userId)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            return ServiceResult<UserProfileDto>.Failure("User not found.");
        }

        return ServiceResult<UserProfileDto>.Success(await ToDtoAsync(user));
    }

    public async Task<ServiceResult<UserProfileDto>> UpdateProfileAsync(int userId, UpdateProfileRequest request)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            return ServiceResult<UserProfileDto>.Failure("User not found.");
        }

        user.FirstName = request.FirstName;
        user.LastName = request.LastName;
        user.PhoneNumber = request.PhoneNumber;

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            return ServiceResult<UserProfileDto>.Failure(result.Errors.Select(e => e.Description).ToArray());
        }

        return ServiceResult<UserProfileDto>.Success(await ToDtoAsync(user));
    }

    public async Task<ServiceResult> ChangePasswordAsync(int userId, ChangePasswordRequest request)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            return ServiceResult.Failure("User not found.");
        }

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            return ServiceResult.Failure(result.Errors.Select(e => e.Description).ToArray());
        }

        return ServiceResult.Success();
    }

    public async Task<List<UserProfileDto>> GetAllUsersAsync()
    {
        var users = await _userManager.Users
            .OrderBy(u => u.Id)
            .ToListAsync();

        var list = new List<UserProfileDto>();
        foreach (var user in users)
        {
            list.Add(await ToDtoAsync(user));
        }

        return list;
    }

    // A user has only ONE role in this project. So: remove old roles, add the new one.
    public async Task<ServiceResult<UserProfileDto>> ChangeRoleAsync(int userId, string role)
    {
        if (!Roles.All.Contains(role))
        {
            return ServiceResult<UserProfileDto>.Failure($"Role '{role}' does not exist.");
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            return ServiceResult<UserProfileDto>.Failure("User not found.");
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, role);

        // Note: the user gets the new role in their token after the next refresh / login.
        return ServiceResult<UserProfileDto>.Success(await ToDtoAsync(user));
    }

    private async Task<UserProfileDto> ToDtoAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);

        return new UserProfileDto
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            FirstName = user.FirstName,
            LastName = user.LastName,
            PhoneNumber = user.PhoneNumber,
            Roles = roles.ToList()
        };
    }
}
