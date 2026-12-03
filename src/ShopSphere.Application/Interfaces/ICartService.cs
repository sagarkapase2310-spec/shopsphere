using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Cart;

namespace ShopSphere.Application.Interfaces;

public interface ICartService
{
    Task<CartDto> GetCartAsync(int userId);

    Task<ServiceResult<CartDto>> AddItemAsync(int userId, AddCartItemRequest request);

    Task<ServiceResult<CartDto>> UpdateItemAsync(int userId, int itemId, UpdateCartItemRequest request);

    Task<ServiceResult<CartDto>> RemoveItemAsync(int userId, int itemId);

    Task<CartDto> ClearCartAsync(int userId);
}
