using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.API.Authorization;
using ShopSphere.API.Extensions;
using ShopSphere.Application.DTOs.Orders;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Common;

namespace ShopSphere.API.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize] // must be logged in for every order API
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    // ================= CUSTOMER =================

    // POST /api/orders
    // Header: Idempotency-Key: <a random id made by the app, one per checkout>
    [HttpPost]
    [Authorize(Policy = Policies.CustomerOnly)]
    public async Task<IActionResult> PlaceOrder(PlaceOrderRequest request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
    {
        var result = await _orderService.PlaceOrderAsync(User.GetUserId(), request, idempotencyKey);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    // GET /api/orders?page=1      -> my orders (10 per page)
    [HttpGet]
    [Authorize(Policy = Policies.CustomerOnly)]
    public async Task<IActionResult> GetMyOrders(int page = 1, int pageSize = 10)
    {
        var orders = await _orderService.GetMyOrdersAsync(User.GetUserId(), page, pageSize);
        return Ok(orders);
    }

    // GET /api/orders/5    -> owner, or any staff member
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetOrder(int id)
    {
        var order = await _orderService.GetOrderAsync(id, User.GetUserId(), IsStaff());
        if (order == null)
        {
            return NotFound(new { message = "Order not found." });
        }

        return Ok(order);
    }

    // POST /api/orders/5/cancel   -> owner (Pending/Confirmed only) or Admin
    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> CancelOrder(int id, CancelOrderRequest? request)
    {
        // Support agents cannot cancel. Only the owner or an admin.
        bool isAdmin = User.IsInRole(Roles.SuperAdmin) || User.IsInRole(Roles.Admin);

        var result = await _orderService.CancelOrderAsync(id, User.GetUserId(), isAdmin, request?.Reason);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    // ================= STAFF =================

    // GET /api/orders/manage?status=Pending&search=SS-2026&page=1
    [HttpGet("manage")]
    [Authorize(Policy = Policies.StaffOnly)]
    public async Task<IActionResult> GetAllOrders(string? status, string? search, int page = 1, int pageSize = 20)
    {
        var result = await _orderService.GetAllOrdersAsync(status, search, page, pageSize);
        return Ok(result);
    }

    // PUT /api/orders/5/status     body: { "status": "Shipped", "note": "Sent by courier" }
    [HttpPut("{id:int}/status")]
    [Authorize(Policy = Policies.StaffOnly)]
    public async Task<IActionResult> ChangeStatus(int id, ChangeOrderStatusRequest request)
    {
        var result = await _orderService.ChangeStatusAsync(id, User.GetUserId(), request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    private bool IsStaff()
    {
        return User.IsInRole(Roles.SuperAdmin) || User.IsInRole(Roles.Admin) || User.IsInRole(Roles.SupportAgent);
    }
}
