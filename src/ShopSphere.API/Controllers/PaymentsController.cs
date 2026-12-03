using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopSphere.API.Authorization;
using ShopSphere.API.Extensions;
using ShopSphere.Application.DTOs.Payments;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Common;

namespace ShopSphere.API.Controllers;

[ApiController]
[Route("api/payments")]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly IWebHostEnvironment _environment;

    public PaymentsController(IPaymentService paymentService, IWebHostEnvironment environment)
    {
        _paymentService = paymentService;
        _environment = environment;
    }

    // POST /api/payments/initiate     body: { "orderId": 5, "method": "Online" }
    [HttpPost("initiate")]
    [Authorize(Policy = Policies.CustomerOnly)]
    public async Task<IActionResult> Initiate(InitiatePaymentRequest request)
    {
        var result = await _paymentService.InitiateAsync(User.GetUserId(), request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    // GET /api/payments/order/5     -> payments of one order (owner or staff)
    [HttpGet("order/{orderId:int}")]
    [Authorize]
    public async Task<IActionResult> GetOrderPayments(int orderId)
    {
        bool isStaff = User.IsInRole(Roles.SuperAdmin) || User.IsInRole(Roles.Admin) || User.IsInRole(Roles.SupportAgent);

        var payments = await _paymentService.GetOrderPaymentsAsync(orderId, User.GetUserId(), isStaff);
        if (payments == null)
        {
            return NotFound(new { message = "Order not found." });
        }

        return Ok(payments);
    }

    // POST /api/payments/webhook
    // Called by the payment gateway, NOT by a user. So no login, but the signature is checked.
    // Header: X-Signature: <HMAC-SHA256 of the body>
    [HttpPost("webhook")]
    [AllowAnonymous]
    [DisableRateLimiting]   // the gateway can send many webhooks; they are protected by the signature
    public async Task<IActionResult> Webhook()
    {
        // Read the body exactly as it came. The signature is made from these exact bytes.
        using var reader = new StreamReader(Request.Body);
        string rawBody = await reader.ReadToEndAsync();

        string? signature = Request.Headers["X-Signature"];

        var result = await _paymentService.ProcessWebhookAsync(rawBody, signature);
        if (!result.Succeeded)
        {
            return Unauthorized(new { message = result.Errors[0] });
        }

        // 200 OK tells the gateway "received, do not send again".
        return Ok(new { received = true });
    }

    // POST /api/payments/test-gateway/complete     body: { "gatewayOrderId": "...", "success": true }
    // ONLY for the test gateway page, and ONLY on the developer machine.
    [HttpPost("test-gateway/complete")]
    [Authorize(Policy = Policies.CustomerOnly)]
    public async Task<IActionResult> CompleteTestPayment(SimulatePaymentRequest request)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var result = await _paymentService.SimulateGatewayAsync(User.GetUserId(), request);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(new { message = "Done" });
    }

    // POST /api/payments/5/verify    -> staff: ask the gateway (reconciliation)
    [HttpPost("{paymentId:int}/verify")]
    [Authorize(Policy = Policies.StaffOnly)]
    public async Task<IActionResult> Verify(int paymentId)
    {
        var result = await _paymentService.VerifyWithGatewayAsync(paymentId);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    // POST /api/payments/5/refund    -> admin only
    [HttpPost("{paymentId:int}/refund")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Refund(int paymentId)
    {
        var result = await _paymentService.RefundAsync(paymentId, User.GetUserId());
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }
}
