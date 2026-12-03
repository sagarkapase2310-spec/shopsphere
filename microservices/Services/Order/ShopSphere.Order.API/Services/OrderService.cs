using Microsoft.EntityFrameworkCore;

namespace ShopSphere.Ordering;

// THE ORDER SAGA (a "saga" = one business process that runs across several services)
// ------------------------------------------------------------------------------------
//
//  1. Customer places order  -> Order saves it (Status Pending, StockStatus Waiting) -> publishes order.placed
//  2. Catalog reserves stock -> publishes catalog.stock-reserved          -> Order: StockStatus = Reserved
//                         or -> publishes catalog.stock-reservation-failed -> Order: Cancelled  (nothing to undo)
//  3. Customer pays          -> Payment publishes payment.succeeded / payment.cod-selected -> Order: Confirmed
//  4. Order cancelled / payment time over -> Order publishes order.status-changed (Cancelled)
//                                         -> Catalog gives the stock back (= COMPENSATION, the "undo" step)
//
// In the monolith all of this was ONE database transaction.
// Now each step is a small local transaction in ONE service, and events connect the steps.
public class OrderService
{
    // How long stock is kept for an unpaid order.
    private const int ReservationMinutes = 30;

    // User id 0 = "the system" (used by background workers and events).
    public const int SystemUserId = 0;

    private readonly OrderDbContext _dbContext;
    private readonly CartService _cartService;
    private readonly ILogger<OrderService> _logger;

    public OrderService(OrderDbContext dbContext, CartService cartService, ILogger<OrderService> logger)
    {
        _dbContext = dbContext;
        _cartService = cartService;
        _logger = logger;
    }

    // =====================================================================
    // PLACE ORDER (saga step 1)
    // =====================================================================
    public async Task<ServiceResult<OrderDetailsDto>> PlaceOrderAsync(int userId, string customerEmail, string customerName,
        PlaceOrderRequest request, string? idempotencyKey)
    {
        // ---- Step 1: Idempotency (same as the monolith) ----
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existingOrder = await FindOrderByKeyAsync(userId, idempotencyKey);
            if (existingOrder != null)
            {
                _logger.LogInformation("Same Idempotency-Key used again. Returning order {OrderNumber}", existingOrder.OrderNumber);
                return ServiceResult<OrderDetailsDto>.Success(existingOrder);
            }
        }

        // ---- Step 2: Read the cart (prices come from the Catalog service) ----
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

        // ---- Step 4: ONE local transaction: order + empty cart + "order.placed" event (outbox) ----
        // We do NOT touch the stock here. The stock belongs to the Catalog service.
        using var transaction = await _dbContext.Database.BeginTransactionAsync();

        try
        {
            var order = new Order
            {
                OrderNumber = "TEMP-" + Guid.NewGuid().ToString("N").Substring(0, 20), // real number is set below
                UserId = userId,
                CustomerName = customerName,      // from the JWT (no call to the Identity service needed)
                CustomerEmail = customerEmail,
                Status = OrderStatus.Pending,
                StockStatus = StockStatus.Waiting,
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
                Note = "Order placed - checking stock",
                ChangedByUserId = userId
            });

            _dbContext.Orders.Add(order);
            await _dbContext.SaveChangesAsync();

            // Now we have the order Id, so we can make the nice order number: SS-20261202-000001
            order.OrderNumber = $"SS-{DateTime.UtcNow:yyyyMMdd}-{order.Id:D6}";

            // Empty the cart.
            await _dbContext.CartItems
                .Where(i => i.Cart.UserId == userId)
                .ExecuteDeleteAsync();

            // The event goes into the outbox table (same transaction). The OutboxPublisher sends it a moment later.
            _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.OrderPlaced, new OrderPlacedEvent
            {
                OrderId = order.Id,
                OrderNumber = order.OrderNumber,
                UserId = userId,
                Items = order.Items.Select(i => new OrderPlacedItem { ProductId = i.ProductId, Quantity = i.Quantity }).ToList()
            }));

            await _dbContext.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation("Order {OrderNumber} placed by user {UserId}. Total {Total}. Waiting for stock.", order.OrderNumber, userId, order.Total);

            var details = await LoadOrderDetailsAsync(order.Id);
            return ServiceResult<OrderDetailsDto>.Success(details!);
        }
        catch (DbUpdateException) when (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            // Two requests with the same key came at the SAME moment. The unique index stopped the second one.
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
    // SAGA: answers from other services (called by OrderSagaConsumer)
    // =====================================================================

    // catalog.stock-reserved
    public async Task MarkStockReservedAsync(int orderId)
    {
        var order = await LoadOrderForChangeAsync(orderId);
        if (order == null || order.StockStatus == StockStatus.Reserved)
        {
            return; // unknown order or already done (duplicate message)
        }

        order.StockStatus = StockStatus.Reserved;

        if (order.Status == OrderStatus.Pending)
        {
            order.StatusHistory.Add(new OrderStatusHistory
            {
                Status = OrderStatus.Pending,
                Note = "Stock reserved - waiting for payment",
                ChangedByUserId = SystemUserId
            });

            // OldStatus "" = "new order" -> the Notification service sends the "we received your order" email.
            _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.OrderStatusChanged, BuildStatusEvent(order, "", "Order placed", SystemUserId)));
        }
        else
        {
            // The order was cancelled while Catalog was still reserving (for example the customer cancelled at once).
            // Send the "Cancelled" status again, so Catalog gives the stock back.
            _logger.LogWarning("Stock reserved for order {OrderNumber} that is already {Status}. Asking Catalog to release it.", order.OrderNumber, order.Status);
            _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.OrderStatusChanged,
                BuildStatusEvent(order, order.Status.ToString(), "Release stock of a closed order", SystemUserId)));
        }

        await _dbContext.SaveChangesAsync();
    }

    // catalog.stock-reservation-failed
    public async Task MarkStockFailedAsync(int orderId, string reason)
    {
        var order = await LoadOrderForChangeAsync(orderId);
        if (order == null || order.StockStatus == StockStatus.Failed)
        {
            return;
        }

        order.StockStatus = StockStatus.Failed;

        if (OrderStatusRules.CanChange(order.Status, OrderStatus.Cancelled))
        {
            await ChangeStatusInternalAsync(order, OrderStatus.Cancelled, $"Cancelled: {reason}", SystemUserId);
        }
        else
        {
            await _dbContext.SaveChangesAsync();
        }
    }

    // payment.succeeded or payment.cod-selected
    public async Task ConfirmByPaymentAsync(int orderId, string note)
    {
        var order = await LoadOrderForChangeAsync(orderId);
        if (order == null)
        {
            return;
        }

        if (order.Status == OrderStatus.Pending)
        {
            await ChangeStatusInternalAsync(order, OrderStatus.Confirmed, note, order.UserId);
        }
        else if (order.Status != OrderStatus.Confirmed)
        {
            // Example: the payment time was over and the order was cancelled, then the money came.
            // The admin must refund it (refund is allowed for Cancelled orders).
            _logger.LogWarning("Payment for order {OrderNumber} came but the order is {Status}. Needs refund.", order.OrderNumber, order.Status);
            await AddHistoryNoteAsync(order, $"{note}, but the order is {order.Status}. Needs refund.");
        }
    }

    // payment.failed -> the order stays Pending (the customer can try again or choose Cash on Delivery)
    public async Task AddPaymentFailedNoteAsync(int orderId, string reason)
    {
        var order = await LoadOrderForChangeAsync(orderId);
        if (order != null)
        {
            await AddHistoryNoteAsync(order, $"Online payment failed: {reason}");
        }
    }

    // payment.refunded -> Returned becomes Refunded. A Cancelled order stays Cancelled.
    public async Task MarkRefundedAsync(int orderId, int adminUserId)
    {
        var order = await LoadOrderForChangeAsync(orderId);
        if (order == null)
        {
            return;
        }

        if (order.Status == OrderStatus.Returned)
        {
            await ChangeStatusInternalAsync(order, OrderStatus.Refunded, "Money refunded", adminUserId);
        }
        else
        {
            await AddHistoryNoteAsync(order, "Money refunded");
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
        return await ToPageAsync(query, page, pageSize);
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

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<OrderStatus>(status, out var statusValue))
        {
            query = query.Where(o => o.Status == statusValue);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string text = search.Trim();
            query = query.Where(o => o.OrderNumber.Contains(text) || o.CustomerEmail.Contains(text));
        }

        return await ToPageAsync(query, page, pageSize);
    }

    // For the Payment service (internal API).
    public async Task<OrderSummary?> GetSummaryAsync(int orderId)
    {
        return await _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.Id == orderId)
            .Select(o => new OrderSummary
            {
                Id = o.Id,
                OrderNumber = o.OrderNumber,
                UserId = o.UserId,
                Status = o.Status.ToString(),
                StockStatus = o.StockStatus.ToString(),
                Total = o.Total
            })
            .FirstOrDefaultAsync();
    }

    // =====================================================================
    // CANCEL (customer or admin) and CHANGE STATUS (staff)
    // =====================================================================
    public async Task<ServiceResult<OrderDetailsDto>> CancelOrderAsync(int orderId, int userId, bool isStaff, string? reason)
    {
        var order = await LoadOrderForChangeAsync(orderId);

        if (order == null || (!isStaff && order.UserId != userId))
        {
            return ServiceResult<OrderDetailsDto>.Failure("Order not found.");
        }

        if (!isStaff && !OrderStatusRules.CustomerCanCancel(order.Status))
        {
            return ServiceResult<OrderDetailsDto>.Failure($"An order that is '{order.Status}' cannot be cancelled.");
        }

        string note = string.IsNullOrWhiteSpace(reason) ? "Cancelled" : $"Cancelled: {reason}";
        return await ChangeStatusInternalAsync(order, OrderStatus.Cancelled, note, userId);
    }

    public async Task<ServiceResult<OrderDetailsDto>> ChangeStatusAsync(int orderId, int staffUserId, ChangeOrderStatusRequest request)
    {
        if (!Enum.TryParse<OrderStatus>(request.Status, out var newStatus))
        {
            return ServiceResult<OrderDetailsDto>.Failure($"'{request.Status}' is not a valid status.");
        }

        var order = await LoadOrderForChangeAsync(orderId);
        if (order == null)
        {
            return ServiceResult<OrderDetailsDto>.Failure("Order not found.");
        }

        // Do not confirm an order before the Catalog service has reserved its stock.
        if (newStatus == OrderStatus.Confirmed && order.StockStatus != StockStatus.Reserved)
        {
            return ServiceResult<OrderDetailsDto>.Failure("The stock of this order is not reserved yet.");
        }

        return await ChangeStatusInternalAsync(order, newStatus, request.Note, staffUserId);
    }

    // =====================================================================
    // RESERVATION EXPIRY (called by ReservationExpiryWorker every minute)
    // =====================================================================
    public async Task<int> CancelExpiredUnpaidOrdersAsync()
    {
        var now = DateTime.UtcNow;

        var expiredOrderIds = await _dbContext.Orders
            .Where(o => o.Status == OrderStatus.Pending && o.ReservationExpiresAt != null && o.ReservationExpiresAt < now)
            .OrderBy(o => o.Id)
            .Select(o => o.Id)
            .Take(50)
            .ToListAsync();

        int count = 0;
        foreach (int orderId in expiredOrderIds)
        {
            var order = await LoadOrderForChangeAsync(orderId);
            var result = await ChangeStatusInternalAsync(order!, OrderStatus.Cancelled,
                "Cancelled automatically: payment was not done in time", SystemUserId);

            if (result.Succeeded)
            {
                count++;
                _logger.LogInformation("Order {OrderNumber} cancelled: reservation expired.", order!.OrderNumber);
            }
        }

        return count;
    }

    // =====================================================================
    // HELPERS
    // =====================================================================

    // The only place where the status is changed.
    // Status + history + event are saved with ONE SaveChanges (= one transaction).
    // We do not give stock back here and we do not send emails here:
    // Catalog and Notification react to the "order.status-changed" event.
    private async Task<ServiceResult<OrderDetailsDto>> ChangeStatusInternalAsync(Order order, OrderStatus newStatus, string? note, int changedByUserId)
    {
        if (!OrderStatusRules.CanChange(order.Status, newStatus))
        {
            return ServiceResult<OrderDetailsDto>.Failure($"Status cannot change from '{order.Status}' to '{newStatus}'.");
        }

        string oldStatus = order.Status.ToString();

        order.Status = newStatus;
        order.StatusHistory.Add(new OrderStatusHistory
        {
            Status = newStatus,
            Note = note,
            ChangedByUserId = changedByUserId
        });

        _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.OrderStatusChanged,
            BuildStatusEvent(order, oldStatus, note, changedByUserId)));

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Order {OrderNumber} status changed {Old} -> {New} by user {UserId}", order.OrderNumber, oldStatus, newStatus, changedByUserId);

        var details = await LoadOrderDetailsAsync(order.Id);
        return ServiceResult<OrderDetailsDto>.Success(details!);
    }

    private async Task AddHistoryNoteAsync(Order order, string note)
    {
        order.StatusHistory.Add(new OrderStatusHistory
        {
            Status = order.Status,
            Note = note,
            ChangedByUserId = SystemUserId
        });
        await _dbContext.SaveChangesAsync();
    }

    private static OrderStatusChangedEvent BuildStatusEvent(Order order, string oldStatus, string? note, int changedByUserId)
    {
        return new OrderStatusChangedEvent
        {
            OrderId = order.Id,
            OrderNumber = order.OrderNumber,
            UserId = order.UserId,
            CustomerName = order.CustomerName,
            CustomerEmail = order.CustomerEmail,
            ShippingAddress = order.ShippingAddress,
            Total = order.Total,
            OldStatus = oldStatus,
            NewStatus = order.Status.ToString(),
            Note = note,
            ChangedByUserId = changedByUserId,
            Items = order.Items.Select(i => new OrderEventItem
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                Quantity = i.Quantity
            }).ToList()
        };
    }

    private async Task<Order?> LoadOrderForChangeAsync(int orderId)
    {
        return await _dbContext.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId);
    }

    private static async Task<PagedResult<OrderListItemDto>> ToPageAsync(IQueryable<Order> query, int page, int pageSize)
    {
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
            StockStatus = order.StockStatus.ToString(),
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
