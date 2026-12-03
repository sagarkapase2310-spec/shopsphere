using Microsoft.EntityFrameworkCore;
using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Orders;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Entities;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.Infrastructure.Services;

public class AddressService : IAddressService
{
    private readonly AppDbContext _dbContext;

    public AddressService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<AddressDto>> GetMyAddressesAsync(int userId)
    {
        var addresses = await _dbContext.Addresses
            .AsNoTracking()   // read only -> EF does not need to track changes (faster, less memory)
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .ToListAsync();

        return addresses.Select(ToDto).ToList();
    }

    public async Task<AddressDto> AddAsync(int userId, AddressRequest request)
    {
        bool isFirstAddress = !await _dbContext.Addresses.AnyAsync(a => a.UserId == userId);

        var address = new Address { UserId = userId };
        CopyValues(request, address);

        // The first address is always the default one.
        if (isFirstAddress)
        {
            address.IsDefault = true;
        }

        if (address.IsDefault)
        {
            await RemoveOtherDefaultsAsync(userId);
        }

        _dbContext.Addresses.Add(address);
        await _dbContext.SaveChangesAsync();

        return ToDto(address);
    }

    public async Task<ServiceResult<AddressDto>> UpdateAsync(int userId, int addressId, AddressRequest request)
    {
        // "a.UserId == userId" makes sure a user can only edit their OWN address.
        var address = await _dbContext.Addresses.FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);
        if (address == null)
        {
            return ServiceResult<AddressDto>.Failure("Address not found.");
        }

        CopyValues(request, address);

        if (address.IsDefault)
        {
            await RemoveOtherDefaultsAsync(userId);
        }

        await _dbContext.SaveChangesAsync();

        return ServiceResult<AddressDto>.Success(ToDto(address));
    }

    public async Task<ServiceResult> DeleteAsync(int userId, int addressId)
    {
        var address = await _dbContext.Addresses.FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);
        if (address == null)
        {
            return ServiceResult.Failure("Address not found.");
        }

        // Deleting is safe: orders keep their own copy of the address text.
        _dbContext.Addresses.Remove(address);
        await _dbContext.SaveChangesAsync();

        return ServiceResult.Success();
    }

    // ---------- helpers ----------

    private async Task RemoveOtherDefaultsAsync(int userId)
    {
        var defaults = await _dbContext.Addresses
            .Where(a => a.UserId == userId && a.IsDefault)
            .ToListAsync();

        foreach (var other in defaults)
        {
            other.IsDefault = false;
        }
    }

    private static void CopyValues(AddressRequest request, Address address)
    {
        address.FullName = request.FullName.Trim();
        address.Phone = request.Phone.Trim();
        address.Line1 = request.Line1.Trim();
        address.Line2 = request.Line2?.Trim();
        address.City = request.City.Trim();
        address.State = request.State.Trim();
        address.PostalCode = request.PostalCode.Trim();
        address.IsDefault = request.IsDefault;
    }

    private static AddressDto ToDto(Address address)
    {
        return new AddressDto
        {
            Id = address.Id,
            FullName = address.FullName,
            Phone = address.Phone,
            Line1 = address.Line1,
            Line2 = address.Line2,
            City = address.City,
            State = address.State,
            PostalCode = address.PostalCode,
            Country = address.Country,
            IsDefault = address.IsDefault
        };
    }
}
