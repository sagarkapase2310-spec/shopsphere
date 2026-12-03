using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Orders;

namespace ShopSphere.Application.Interfaces;

public interface IOrderService
{
    // ----- Customer -----
    Task<ServiceResult<OrderDetailsDto>> PlaceOrderAsync(int userId, PlaceOrderRequest request, string? idempotencyKey);

    Task<PagedResult<OrderListItemDto>> GetMyOrdersAsync(int userId, int page, int pageSize);

    // isStaff = true -> can see any order. false -> only own orders.
    Task<OrderDetailsDto?> GetOrderAsync(int orderId, int userId, bool isStaff);

    Task<ServiceResult<OrderDetailsDto>> CancelOrderAsync(int orderId, int userId, bool isStaff, string? reason);

    // ----- Staff -----
    Task<PagedResult<OrderListItemDto>> GetAllOrdersAsync(string? status, string? search, int page, int pageSize);

    Task<ServiceResult<OrderDetailsDto>> ChangeStatusAsync(int orderId, int staffUserId, ChangeOrderStatusRequest request);

    // ----- Background job -----
    // Cancels unpaid orders whose stock reservation time is over. Returns how many were cancelled.
    Task<int> CancelExpiredUnpaidOrdersAsync();
}
