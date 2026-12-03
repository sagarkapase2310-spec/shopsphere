using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Orders;

namespace ShopSphere.Application.Interfaces;

public interface IAddressService
{
    Task<List<AddressDto>> GetMyAddressesAsync(int userId);

    Task<AddressDto> AddAsync(int userId, AddressRequest request);

    Task<ServiceResult<AddressDto>> UpdateAsync(int userId, int addressId, AddressRequest request);

    Task<ServiceResult> DeleteAsync(int userId, int addressId);
}
