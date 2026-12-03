using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Orders;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Common;
using ShopSphere.Domain.Entities;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.Infrastructure.Services;

public class OrderService : IOrderService
{
    // How long stock is kept for an unpaid order.
    private const int ReservationMinutes = 30;

    // User id 0 = "the system" (used by the background job).
    public const int SystemUserId = 0;

    private readonly AppDbContext _dbContext;
    private readonly ICartService _cartService;
    private readonly IInventoryService _inventoryService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        AppDbContext dbContext,
        ICartService cartService,
        IInventoryService inventoryService,
        INotificationService notificationService,
        ILogger<OrderService> logger)
    {
        _dbContext = dbContext;
        _cartService = cartService;
        _inventoryService = inventoryService;
        _notificationService = notificationService;
        _logger = logger;
    }

    // =====================================================================
    // PLACE ORDER
    // =====================================================================
    public async Task<ServiceResult<OrderDetailsDto>> PlaceOrderAsync(int userId, PlaceOrderRequest request, string? idempotencyKey)
    {
        // ---- Step 1: Idempotency ----
        // Did this user already send an order with the same key? Then return that order, do not create a new one.
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existingOrder = await FindOrderByKeyAsync(userId, idempotencyKey);
            if (existingOrder != null)
            {
                _logger.LogInformation("Same Idempotency-Key used again. Returning order {OrderNumber}", existingOrder.OrderNumber);
                return ServiceResult<OrderDetailsDto>.Success(existingOrder);
            }
        }

        // ---- Step 2: Read the cart (prices and totals are calculated by the CartService) ----
        var cart = await _cartService.GetCartAsync(userId);

        if (cart.Items.Count == 0)
        {
            return ServiceResult<OrderDetailsDto>.Failure("Your cart is empty.");
        }

        if (cart.HasProblems)
        {
            return ServiceResult<OrderDetailsDto>.Failure("Some items in your cart are not available. Please check your cart first.");
        }

        // ---- Step 3: Addresses (they must belong to this user) ----
        var shippingAddress = await _dbContext.Addresses
            .FirstOrDefaultAsync(a => a.Id == request.ShippingAddressId && a.UserId == userId);
        if (shippingAddress == null)
        {
            return ServiceResult<OrderDetailsDto>.Failure("Shipping address not found.");
        }

        var billingAddress = shippingAddress;
        if (request.BillingAddressId != null)
        {
            billingAddress = await _dbContext.Addresses
                .FirstOrDefaultAsync(a => a.Id == request.BillingAddressId && a.UserId == userId);
            if (billingAddress == null)
            {
                return ServiceResult<OrderDetailsDto>.Failure("Billing address not found.");
            }
        }

        var user = await _dbContext.Users.FindAsync(userId);
        if (user == null)
        {
            return ServiceResult<OrderDetailsDto>.Failure("User not found.");
        }

        // ---- Step 4: Database transaction ----
        // Everything below is ONE unit of work: stock change + order + empty cart.
        // If anything fails, the database goes back to how it was before (rollback).
        using var transaction = await _dbContext.Database.BeginTransactionAsync();

        try
        {
            // 4a. Reserve (take) the stock. InventoryService does it with ONE safe SQL statement,
            // so 2 customers buying the last item at the same moment cannot both get it.
            foreach (var item in cart.Items)
            {
                bool reserved = await _inventoryService.TryRemoveStockAsync(item.ProductId, item.Quantity);
                if (!reserved)
                {
                    await transaction.RollbackAsync();
                    return ServiceResult<OrderDetailsDto>.Failure($"Sorry, '{item.ProductName}' does not have enough stock any more.");
                }
            }

            // 4b. Create the order. Item name, SKU and price are COPIED (snapshot).
            var order = new Order
            {
                OrderNumber = "TEMP-" + Guid.NewGuid().ToString("N").Substring(0, 20), // real number is set below
                UserId = userId,
                CustomerName = $"{user.FirstName} {user.LastName}",
                CustomerEmail = user.Email ?? string.Empty,
                Status = OrderStatus.Pending,
                Subtotal = cart.Subtotal,
                Discount = cart.Discount,
                ShippingFee = cart.ShippingFee,
                Total = cart.Total,
                ShippingName = shippingAddress.FullName,
                ShippingPhone = shippingAddress.Phone,
                ShippingAddress = shippingAddress.ToSingleLine(),
                BillingName = billingAddress.FullName,
                BillingPhone = billingAddress.Phone,
                BillingAddress = billingAddress.ToSingleLine(),
                ReservationExpiresAt = DateTime.UtcNow.AddMinutes(ReservationMinutes),
                IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey
            };

            foreach (var item in cart.Items)
            {
                order.Items.Add(new OrderItem
                {
                    ProductId = item.ProductId,
                    ProductName = item.ProductName,
                    Sku = item.Sku,
                    UnitPrice = item.UnitPrice,
                    Quantity = item.Quantity,
                    LineTotal = item.LineTotal
                });
            }

            order.StatusHistory.Add(new OrderStatusHistory
            {
                Status = OrderStatus.Pending,
                Note = "Order placed",
                ChangedByUserId = userId
            });

            _dbContext.Orders.Add(order);
            await _dbContext.SaveChangesAsync();

            // 4c. Now we have the order Id, so we can make the nice order number: SS-20261202-000001
            order.OrderNumber = $"SS-{DateTime.UtcNow:yyyyMMdd}-{order.Id:D6}";

            // 4d. Stock history: one row per product, linked to this order.
            foreach (var item in order.Items)
            {
                await _inventoryService.RecordTransactionAsync(item.ProductId, InventoryTransactionType.OrderPlaced,
                    -item.Quantity, order.Id, userId, $"Order {order.OrderNumber}");
            }

            // 4e. Empty the cart.
            await _dbContext.CartItems
                .Where(i => i.Cart.UserId == userId)
                .ExecuteDeleteAsync();

            await _dbContext.SaveChangesAsync();

            // 4f. All good -> save everything for real.
            await transaction.CommitAsync();

            _logger.LogInformation("Order {OrderNumber} placed by user {UserId}. Total {Total}", order.OrderNumber, userId, order.Total);

            // 5. AFTER the commit: put emails in the queue (the customer does not wait for them).
            await _notificationService.QueueOrderEmailAsync(order.Id, NotificationType.OrderPlaced);

            foreach (var item in order.Items)
            {
                await _notificationService.QueueLowStockAlertIfNeededAsync(item.ProductId, item.Quantity);
            }

            var details = await LoadOrderDetailsAsync(order.Id);
            return ServiceResult<OrderDetailsDto>.Success(details!);
        }
        catch (DbUpdateException) when (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            // Two requests with the same key came at the SAME moment.
            // The database unique index stopped the second one. Return the first order.
            await transaction.RollbackAsync();
            _dbContext.ChangeTracker.Clear();

            var existingOrder = await FindOrderByKeyAsync(userId, idempotencyKey);
            if (existingOrder != null)
            {
                return ServiceResult<OrderDetailsDto>.Success(existingOrder);
            }

            throw;
        }
    }

    // =====================================================================
    // READ
    // =====================================================================
    public async Task<PagedResult<OrderListItemDto>> GetMyOrdersAsync(int userId, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 50) pageSize = 10;

        var query = _dbContext.Orders.AsNoTracking().Where(o => o.UserId == userId);

        int totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new OrderListItemDto
            {
                Id = o.Id,
                OrderNumber = o.OrderNumber,
                Status = o.Status.ToString(),
                Total = o.Total,
                ItemCount = o.Items.Sum(i => i.Quantity),
                CustomerName = o.CustomerName,
                CustomerEmail = o.CustomerEmail,
                CreatedAt = o.CreatedAt
            })
            .ToListAsync();

        return new PagedResult<OrderListItemDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<OrderDetailsDto?> GetOrderAsync(int orderId, int userId, bool isStaff)
    {
        var details = await LoadOrderDetailsAsync(orderId);
        if (details == null)
        {
            return null;
        }

        // Customers can only see their own orders.
        if (!isStaff)
        {
            bool isOwner = await _dbContext.Orders.AnyAsync(o => o.Id == orderId && o.UserId == userId);
            if (!isOwner)
            {
                return null; // we answer "not found", so nobody can guess other order ids
            }
        }

        return details;
    }

    public async Task<PagedResult<OrderListItemDto>> GetAllOrdersAsync(string? status, string? search, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 50) pageSize = 20;

        var query = _dbContext.Orders.AsNoTracking();

        // Filter by status (only if it is a real status name).
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<OrderStatus>(status, out var statusValue))
        {
            query = query.Where(o => o.Status == statusValue);
        }

        // Search by order number or customer email.
        if (!string.IsNullOrWhiteSpace(search))
        {
            string text = search.Trim();
            query = query.Where(o => o.OrderNumber.Contains(text) || o.CustomerEmail.Contains(text));
        }

        int totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new OrderListItemDto
            {
                Id = o.Id,
                OrderNumber = o.OrderNumber,
                Status = o.Status.ToString(),
                Total = o.Total,
                ItemCount = o.Items.Sum(i => i.Quantity),
                CustomerName = o.CustomerName,
                CustomerEmail = o.CustomerEmail,
                CreatedAt = o.CreatedAt
            })
            .ToListAsync();

        return new PagedResult<OrderListItemDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    // =====================================================================
    // CANCEL (customer or staff)
    // =====================================================================
    public async Task<ServiceResult<OrderDetailsDto>> CancelOrderAsync(int orderId, int userId, bool isStaff, string? reason)
    {
        var order = await _dbContext.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null || (!isStaff && order.UserId != userId))
        {
            return ServiceResult<OrderDetailsDto>.Failure("Order not found.");
        }

        // Customers can cancel only Pending / Confirmed orders.
        if (!isStaff && !OrderStatusRules.CustomerCanCancel(order.Status))
        {
            return ServiceResult<OrderDetailsDto>.Failure($"An order that is '{order.Status}' cannot be cancelled.");
        }

        string note = string.IsNullOrWhiteSpace(reason) ? "Cancelled" : $"Cancelled: {reason}";
        return await ChangeStatusInternalAsync(order, OrderStatus.Cancelled, note, userId);
    }

    // =====================================================================
    // CHANGE STATUS (staff)
    // =====================================================================
    public async Task<ServiceResult<OrderDetailsDto>> ChangeStatusAsync(int orderId, int staffUserId, ChangeOrderStatusRequest request)
    {
        if (!Enum.TryParse<OrderStatus>(request.Status, out var newStatus))
        {
            return ServiceResult<OrderDetailsDto>.Failure($"'{request.Status}' is not a valid status.");
        }

        var order = await _dbContext.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            return ServiceResult<OrderDetailsDto>.Failure("Order not found.");
        }

        return await ChangeStatusInternalAsync(order, newStatus, request.Note, staffUserId);
    }

    // =====================================================================
    // RESERVATION EXPIRY (called by the background job every minute)
    // =====================================================================
    public async Task<int> CancelExpiredUnpaidOrdersAsync()
    {
        var now = DateTime.UtcNow;

        // Pending = not paid and no Cash on Delivery chosen. Time is over.
        var expiredOrders = await _dbContext.Orders
            .Include(o => o.Items)
            .Where(o => o.Status == OrderStatus.Pending && o.ReservationExpiresAt != null && o.ReservationExpiresAt < now)
            .OrderBy(o => o.Id)
            .Take(50)
            .ToListAsync();

        int count = 0;
        foreach (var order in expiredOrders)
        {
            var result = await ChangeStatusInternalAsync(order, OrderStatus.Cancelled,
                "Cancelled automatically: payment was not done in time", SystemUserId);

            if (result.Succeeded)
            {
                count++;
                _logger.LogInformation("Order {OrderNumber} cancelled: reservation expired.", order.OrderNumber);
            }
        }

        return count;
    }

    // =====================================================================
    // HELPERS
    // =====================================================================

    // The only place where the status is changed. It checks the rules and gives back stock when needed.
    private async Task<ServiceResult<OrderDetailsDto>> ChangeStatusInternalAsync(Order order, OrderStatus newStatus, string? note, int changedByUserId)
    {
        if (!OrderStatusRules.CanChange(order.Status, newStatus))
        {
            return ServiceResult<OrderDetailsDto>.Failure($"Status cannot change from '{order.Status}' to '{newStatus}'.");
        }

        using var transaction = await _dbContext.Database.BeginTransactionAsync();

        // Cancelled or payment failed -> release the reserved stock (and write it in the stock history).
        if (newStatus == OrderStatus.Cancelled || newStatus == OrderStatus.PaymentFailed)
        {
            foreach (var item in order.Items)
            {
                await _inventoryService.AddStockAsync(item.ProductId, item.Quantity);
                await _inventoryService.RecordTransactionAsync(item.ProductId, InventoryTransactionType.OrderReleased,
                    item.Quantity, order.Id, changedByUserId, $"Order {order.OrderNumber} {newStatus}");
            }
        }

        // Cash on Delivery: when the order is delivered, the cash is collected -> payment succeeded.
        if (newStatus == OrderStatus.Delivered)
        {
            var codPayment = await _dbContext.Payments.FirstOrDefaultAsync(p =>
                p.OrderId == order.Id && p.Method == PaymentMethod.CashOnDelivery && p.Status == PaymentStatus.Pending);

            if (codPayment != null)
            {
                codPayment.Status = PaymentStatus.Succeeded;
                codPayment.PaidAt = DateTime.UtcNow;
            }
        }

        order.Status = newStatus;
        order.StatusHistory.Add(new OrderStatusHistory
        {
            Status = newStatus,
            Note = note,
            ChangedByUserId = changedByUserId
        });

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation("Order {OrderNumber} status changed to {Status} by user {UserId}", order.OrderNumber, newStatus, changedByUserId);

        // AFTER the commit: tell the customer (email goes through the background queue).
        if (newStatus == OrderStatus.Confirmed)
        {
            await _notificationService.QueueOrderEmailAsync(order.Id, NotificationType.OrderConfirmed);
        }
        else if (newStatus == OrderStatus.Shipped)
        {
            await _notificationService.QueueOrderEmailAsync(order.Id, NotificationType.OrderShipped);
        }
        else if (newStatus == OrderStatus.Delivered)
        {
            await _notificationService.QueueOrderEmailAsync(order.Id, NotificationType.OrderDelivered);
        }
        else if (newStatus == OrderStatus.Cancelled)
        {
            await _notificationService.QueueOrderEmailAsync(order.Id, NotificationType.OrderCancelled);
        }

        var details = await LoadOrderDetailsAsync(order.Id);
        return ServiceResult<OrderDetailsDto>.Success(details!);
    }

    private async Task<OrderDetailsDto?> FindOrderByKeyAsync(int userId, string idempotencyKey)
    {
        int orderId = await _dbContext.Orders
            .Where(o => o.UserId == userId && o.IdempotencyKey == idempotencyKey)
            .Select(o => o.Id)
            .FirstOrDefaultAsync();

        if (orderId == 0)
        {
            return null;
        }

        return await LoadOrderDetailsAsync(orderId);
    }

    private async Task<OrderDetailsDto?> LoadOrderDetailsAsync(int orderId)
    {
        var order = await _dbContext.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.StatusHistory)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            return null;
        }

        return new OrderDetailsDto
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            Status = order.Status.ToString(),
            CreatedAt = order.CreatedAt,
            CustomerName = order.CustomerName,
            CustomerEmail = order.CustomerEmail,
            Subtotal = order.Subtotal,
            Discount = order.Discount,
            ShippingFee = order.ShippingFee,
            Total = order.Total,
            ShippingName = order.ShippingName,
            ShippingPhone = order.ShippingPhone,
            ShippingAddress = order.ShippingAddress,
            BillingName = order.BillingName,
            BillingPhone = order.BillingPhone,
            BillingAddress = order.BillingAddress,
            Items = order.Items.OrderBy(i => i.Id).Select(i => new OrderItemDto
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                Sku = i.Sku,
                UnitPrice = i.UnitPrice,
                Quantity = i.Quantity,
                LineTotal = i.LineTotal
            }).ToList(),
            History = order.StatusHistory.OrderBy(h => h.Id).Select(h => new OrderHistoryDto
            {
                Status = h.Status.ToString(),
                Note = h.Note,
                ChangedAt = h.CreatedAt
            }).ToList(),
            CanCancel = OrderStatusRules.CustomerCanCancel(order.Status),
            AllowedNextStatuses = OrderStatusRules.GetNextStatuses(order.Status).Select(s => s.ToString()).ToList()
        };
    }
}
