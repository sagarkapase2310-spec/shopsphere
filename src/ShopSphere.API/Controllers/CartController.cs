using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.API.Authorization;
using ShopSphere.API.Extensions;
using ShopSphere.Application.DTOs.Cart;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.API.Controllers;

// The cart of the logged-in customer.
// The user id always comes from the JWT, never from the request,
// so a customer can only see and change their OWN cart.
[ApiController]
[Route("api/cart")]
[Authorize(Policy = Policies.CustomerOnly)]
public class CartController : ControllerBase
{
    private readonly ICartService _cartService;

    public CartController(ICartService cartService)
    {
        _cartService = cartService;
    }

    // GET /api/cart
    [HttpGet]
    public async Task<IActionResult> GetCart()
    {
        var cart = await _cartService.GetCartAsync(User.GetUserId());
        return Ok(cart);
    }

    // POST /api/cart/items     body: { "productId": 5, "quantity": 1 }
    [HttpPost("items")]
    public async Task<IActionResult> AddItem(AddCartItemRequest request)
    {
        var result = await _cartService.AddItemAsync(User.GetUserId(), request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    // PUT /api/cart/items/3    body: { "quantity": 2 }
    [HttpPut("items/{itemId:int}")]
    public async Task<IActionResult> UpdateItem(int itemId, UpdateCartItemRequest request)
    {
        var result = await _cartService.UpdateItemAsync(User.GetUserId(), itemId, request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    // DELETE /api/cart/items/3
    [HttpDelete("items/{itemId:int}")]
    public async Task<IActionResult> RemoveItem(int itemId)
    {
        var result = await _cartService.RemoveItemAsync(User.GetUserId(), itemId);
        if (!result.Succeeded)
        {
            return NotFound(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    // DELETE /api/cart     (empty the whole cart)
    [HttpDelete]
    public async Task<IActionResult> ClearCart()
    {
        var cart = await _cartService.ClearCartAsync(User.GetUserId());
        return Ok(cart);
    }
}
