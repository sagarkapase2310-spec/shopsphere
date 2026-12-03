using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ShopSphere.Ordering;

// The address book of the logged-in customer.
[ApiController]
[Route("api/addresses")]
[Authorize(Policy = Policies.CustomerOnly)]
public class AddressesController : ControllerBase
{
    private readonly AddressService _addressService;

    public AddressesController(AddressService addressService)
    {
        _addressService = addressService;
    }

    // GET /api/addresses
    [HttpGet]
    public async Task<IActionResult> GetMyAddresses()
    {
        var addresses = await _addressService.GetMyAddressesAsync(User.GetUserId());
        return Ok(addresses);
    }

    // POST /api/addresses
    [HttpPost]
    public async Task<IActionResult> Add(AddressRequest request)
    {
        var address = await _addressService.AddAsync(User.GetUserId(), request);
        return StatusCode(StatusCodes.Status201Created, address);
    }

    // PUT /api/addresses/3
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, AddressRequest request)
    {
        var result = await _addressService.UpdateAsync(User.GetUserId(), id, request);
        if (!result.Succeeded)
        {
            return NotFound(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    // DELETE /api/addresses/3
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _addressService.DeleteAsync(User.GetUserId(), id);
        if (!result.Succeeded)
        {
            return NotFound(new { message = result.Errors[0] });
        }

        return NoContent();
    }
}
