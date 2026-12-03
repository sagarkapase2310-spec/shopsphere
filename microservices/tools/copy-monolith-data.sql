-- =====================================================================
-- ONE-TIME COPY: monolith database (ShopSphereDb) -> 5 microservice databases
-- =====================================================================
-- What it does:
--   1. Deletes the sample/test data in the 5 new databases.
--   2. Copies every row from ShopSphereDb, KEEPING THE SAME IDs
--      (so user 5 is user 5 everywhere, product 3 is product 3 everywhere).
-- Before running: start every service ONCE (so the tables exist), then STOP all services.
-- Run:  sqlcmd -S UTS-SAGARK -U sa -P <password> -I -i copy-monolith-data.sql
-- In real life this is called a "data migration" and is the hardest part of moving to microservices.
-- =====================================================================
SET NOCOUNT ON;
SET XACT_ABORT ON;   -- any error = stop and undo everything
BEGIN TRANSACTION;

-- ---------- 1. Empty the new databases ----------
DELETE FROM ShopSphere_IdentityDb.dbo.RefreshTokens;
DELETE FROM ShopSphere_IdentityDb.dbo.UserRoles;
DELETE FROM ShopSphere_IdentityDb.dbo.UserClaims;
DELETE FROM ShopSphere_IdentityDb.dbo.UserLogins;
DELETE FROM ShopSphere_IdentityDb.dbo.UserTokens;
DELETE FROM ShopSphere_IdentityDb.dbo.RoleClaims;
DELETE FROM ShopSphere_IdentityDb.dbo.Users;
DELETE FROM ShopSphere_IdentityDb.dbo.Roles;
DELETE FROM ShopSphere_IdentityDb.dbo.OutboxMessages;
DELETE FROM ShopSphere_CatalogDb.dbo.ProductImages;
DELETE FROM ShopSphere_CatalogDb.dbo.InventoryTransactions;
DELETE FROM ShopSphere_CatalogDb.dbo.Products;
DELETE FROM ShopSphere_CatalogDb.dbo.Categories;
DELETE FROM ShopSphere_CatalogDb.dbo.OutboxMessages;
DELETE FROM ShopSphere_CatalogDb.dbo.ProcessedMessages;
DELETE FROM ShopSphere_OrderDb.dbo.CartItems;
DELETE FROM ShopSphere_OrderDb.dbo.Carts;
DELETE FROM ShopSphere_OrderDb.dbo.OrderStatusHistory;
DELETE FROM ShopSphere_OrderDb.dbo.OrderItems;
DELETE FROM ShopSphere_OrderDb.dbo.Orders;
DELETE FROM ShopSphere_OrderDb.dbo.Addresses;
DELETE FROM ShopSphere_OrderDb.dbo.OutboxMessages;
DELETE FROM ShopSphere_OrderDb.dbo.ProcessedMessages;
DELETE FROM ShopSphere_PaymentDb.dbo.PaymentEvents;
DELETE FROM ShopSphere_PaymentDb.dbo.Payments;
DELETE FROM ShopSphere_PaymentDb.dbo.OutboxMessages;
DELETE FROM ShopSphere_PaymentDb.dbo.ProcessedMessages;
DELETE FROM ShopSphere_NotificationDb.dbo.Notifications;

-- ---------- 2. Copy the data (same ids) ----------

-- Roles  ->  ShopSphere_IdentityDb
SET IDENTITY_INSERT ShopSphere_IdentityDb.dbo.Roles ON;
INSERT INTO ShopSphere_IdentityDb.dbo.Roles ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
SELECT s.[Id], s.[Name], s.[NormalizedName], s.[ConcurrencyStamp]
FROM ShopSphereDb.dbo.Roles s;
PRINT 'Roles: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_IdentityDb.dbo.Roles OFF;

-- Users  ->  ShopSphere_IdentityDb
SET IDENTITY_INSERT ShopSphere_IdentityDb.dbo.Users ON;
INSERT INTO ShopSphere_IdentityDb.dbo.Users ([Id], [FirstName], [LastName], [CreatedAt], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
SELECT s.[Id], s.[FirstName], s.[LastName], s.[CreatedAt], s.[UserName], s.[NormalizedUserName], s.[Email], s.[NormalizedEmail], s.[EmailConfirmed], s.[PasswordHash], s.[SecurityStamp], s.[ConcurrencyStamp], s.[PhoneNumber], s.[PhoneNumberConfirmed], s.[TwoFactorEnabled], s.[LockoutEnd], s.[LockoutEnabled], s.[AccessFailedCount]
FROM ShopSphereDb.dbo.Users s;
PRINT 'Users: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_IdentityDb.dbo.Users OFF;

-- UserRoles  ->  ShopSphere_IdentityDb
INSERT INTO ShopSphere_IdentityDb.dbo.UserRoles ([UserId], [RoleId])
SELECT s.[UserId], s.[RoleId]
FROM ShopSphereDb.dbo.UserRoles s;
PRINT 'UserRoles: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';

-- Categories  ->  ShopSphere_CatalogDb
SET IDENTITY_INSERT ShopSphere_CatalogDb.dbo.Categories ON;
INSERT INTO ShopSphere_CatalogDb.dbo.Categories ([Id], [Name], [Description], [IsActive], [ParentCategoryId], [CreatedAt], [UpdatedAt])
SELECT s.[Id], s.[Name], s.[Description], s.[IsActive], s.[ParentCategoryId], s.[CreatedAt], s.[UpdatedAt]
FROM ShopSphereDb.dbo.Categories s;
PRINT 'Categories: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_CatalogDb.dbo.Categories OFF;

-- Products  ->  ShopSphere_CatalogDb
SET IDENTITY_INSERT ShopSphere_CatalogDb.dbo.Products ON;
INSERT INTO ShopSphere_CatalogDb.dbo.Products ([Id], [Name], [Description], [Sku], [Price], [StockQuantity], [LowStockThreshold], [IsActive], [IsDeleted], [CategoryId], [CreatedAt], [UpdatedAt])
SELECT s.[Id], s.[Name], s.[Description], s.[Sku], s.[Price], s.[StockQuantity], s.[LowStockThreshold], s.[IsActive], s.[IsDeleted], s.[CategoryId], s.[CreatedAt], s.[UpdatedAt]
FROM ShopSphereDb.dbo.Products s;
PRINT 'Products: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_CatalogDb.dbo.Products OFF;

-- ProductImages  ->  ShopSphere_CatalogDb
SET IDENTITY_INSERT ShopSphere_CatalogDb.dbo.ProductImages ON;
INSERT INTO ShopSphere_CatalogDb.dbo.ProductImages ([Id], [ProductId], [ImageUrl], [IsMain], [CreatedAt], [UpdatedAt])
SELECT s.[Id], s.[ProductId], s.[ImageUrl], s.[IsMain], s.[CreatedAt], s.[UpdatedAt]
FROM ShopSphereDb.dbo.ProductImages s;
PRINT 'ProductImages: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_CatalogDb.dbo.ProductImages OFF;

-- InventoryTransactions  ->  ShopSphere_CatalogDb
SET IDENTITY_INSERT ShopSphere_CatalogDb.dbo.InventoryTransactions ON;
INSERT INTO ShopSphere_CatalogDb.dbo.InventoryTransactions ([Id], [ProductId], [Type], [QuantityChange], [StockAfter], [OrderId], [Note], [ChangedByUserId], [CreatedAt], [UpdatedAt])
SELECT s.[Id], s.[ProductId], s.[Type], s.[QuantityChange], s.[StockAfter], s.[OrderId], s.[Note], s.[ChangedByUserId], s.[CreatedAt], s.[UpdatedAt]
FROM ShopSphereDb.dbo.InventoryTransactions s;
PRINT 'InventoryTransactions: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_CatalogDb.dbo.InventoryTransactions OFF;

-- Addresses  ->  ShopSphere_OrderDb
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.Addresses ON;
INSERT INTO ShopSphere_OrderDb.dbo.Addresses ([Id], [UserId], [FullName], [Phone], [Line1], [Line2], [City], [State], [PostalCode], [Country], [IsDefault], [CreatedAt], [UpdatedAt])
SELECT s.[Id], s.[UserId], s.[FullName], s.[Phone], s.[Line1], s.[Line2], s.[City], s.[State], s.[PostalCode], s.[Country], s.[IsDefault], s.[CreatedAt], s.[UpdatedAt]
FROM ShopSphereDb.dbo.Addresses s;
PRINT 'Addresses: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.Addresses OFF;

-- Carts  ->  ShopSphere_OrderDb
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.Carts ON;
INSERT INTO ShopSphere_OrderDb.dbo.Carts ([Id], [UserId], [LastReminderSentAt], [CreatedAt], [UpdatedAt], [CustomerEmail], [CustomerName])
SELECT s.[Id], s.[UserId], s.[LastReminderSentAt], s.[CreatedAt], s.[UpdatedAt], ISNULL((SELECT u.Email FROM ShopSphereDb.dbo.Users u WHERE u.Id = s.UserId), ''), ISNULL((SELECT u.FirstName + ' ' + u.LastName FROM ShopSphereDb.dbo.Users u WHERE u.Id = s.UserId), '')
FROM ShopSphereDb.dbo.Carts s;
PRINT 'Carts: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.Carts OFF;

-- CartItems  ->  ShopSphere_OrderDb
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.CartItems ON;
INSERT INTO ShopSphere_OrderDb.dbo.CartItems ([Id], [CartId], [ProductId], [Quantity], [CreatedAt], [UpdatedAt])
SELECT s.[Id], s.[CartId], s.[ProductId], s.[Quantity], s.[CreatedAt], s.[UpdatedAt]
FROM ShopSphereDb.dbo.CartItems s;
PRINT 'CartItems: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.CartItems OFF;

-- Orders  ->  ShopSphere_OrderDb
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.Orders ON;
INSERT INTO ShopSphere_OrderDb.dbo.Orders ([Id], [OrderNumber], [UserId], [CustomerName], [CustomerEmail], [Status], [Subtotal], [Discount], [ShippingFee], [Total], [ShippingName], [ShippingPhone], [ShippingAddress], [BillingName], [BillingPhone], [BillingAddress], [ReservationExpiresAt], [IdempotencyKey], [CreatedAt], [UpdatedAt], [StockStatus])
SELECT s.[Id], s.[OrderNumber], s.[UserId], s.[CustomerName], s.[CustomerEmail], s.[Status], s.[Subtotal], s.[Discount], s.[ShippingFee], s.[Total], s.[ShippingName], s.[ShippingPhone], s.[ShippingAddress], s.[BillingName], s.[BillingPhone], s.[BillingAddress], s.[ReservationExpiresAt], s.[IdempotencyKey], s.[CreatedAt], s.[UpdatedAt], 'Reserved'
FROM ShopSphereDb.dbo.Orders s;
PRINT 'Orders: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.Orders OFF;

-- OrderItems  ->  ShopSphere_OrderDb
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.OrderItems ON;
INSERT INTO ShopSphere_OrderDb.dbo.OrderItems ([Id], [OrderId], [ProductId], [ProductName], [Sku], [UnitPrice], [Quantity], [LineTotal], [CreatedAt], [UpdatedAt])
SELECT s.[Id], s.[OrderId], s.[ProductId], s.[ProductName], s.[Sku], s.[UnitPrice], s.[Quantity], s.[LineTotal], s.[CreatedAt], s.[UpdatedAt]
FROM ShopSphereDb.dbo.OrderItems s;
PRINT 'OrderItems: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.OrderItems OFF;

-- OrderStatusHistory  ->  ShopSphere_OrderDb
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.OrderStatusHistory ON;
INSERT INTO ShopSphere_OrderDb.dbo.OrderStatusHistory ([Id], [OrderId], [Status], [Note], [ChangedByUserId], [CreatedAt], [UpdatedAt])
SELECT s.[Id], s.[OrderId], s.[Status], s.[Note], s.[ChangedByUserId], s.[CreatedAt], s.[UpdatedAt]
FROM ShopSphereDb.dbo.OrderStatusHistory s;
PRINT 'OrderStatusHistory: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_OrderDb.dbo.OrderStatusHistory OFF;

-- Payments  ->  ShopSphere_PaymentDb
SET IDENTITY_INSERT ShopSphere_PaymentDb.dbo.Payments ON;
INSERT INTO ShopSphere_PaymentDb.dbo.Payments ([Id], [OrderId], [Method], [Status], [Amount], [GatewayOrderId], [GatewayPaymentId], [GatewayRefundId], [FailureReason], [PaidAt], [RefundedAt], [CreatedAt], [UpdatedAt], [UserId])
SELECT s.[Id], s.[OrderId], s.[Method], s.[Status], s.[Amount], s.[GatewayOrderId], s.[GatewayPaymentId], s.[GatewayRefundId], s.[FailureReason], s.[PaidAt], s.[RefundedAt], s.[CreatedAt], s.[UpdatedAt], (SELECT o.UserId FROM ShopSphereDb.dbo.Orders o WHERE o.Id = s.OrderId)
FROM ShopSphereDb.dbo.Payments s;
PRINT 'Payments: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_PaymentDb.dbo.Payments OFF;

-- PaymentEvents  ->  ShopSphere_PaymentDb
SET IDENTITY_INSERT ShopSphere_PaymentDb.dbo.PaymentEvents ON;
INSERT INTO ShopSphere_PaymentDb.dbo.PaymentEvents ([Id], [EventId], [EventType], [GatewayOrderId], [Payload], [CreatedAt], [UpdatedAt])
SELECT s.[Id], s.[EventId], s.[EventType], s.[GatewayOrderId], s.[Payload], s.[CreatedAt], s.[UpdatedAt]
FROM ShopSphereDb.dbo.PaymentEvents s;
PRINT 'PaymentEvents: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_PaymentDb.dbo.PaymentEvents OFF;

-- Notifications  ->  ShopSphere_NotificationDb   (new columns filled by default: EventId)
SET IDENTITY_INSERT ShopSphere_NotificationDb.dbo.Notifications ON;
INSERT INTO ShopSphere_NotificationDb.dbo.Notifications ([Id], [UserId], [ToEmail], [Type], [Subject], [Body], [Status], [Attempts], [LastError], [SentAt], [CreatedAt], [UpdatedAt])
SELECT s.[Id], s.[UserId], s.[ToEmail], s.[Type], s.[Subject], s.[Body], s.[Status], s.[Attempts], s.[LastError], s.[SentAt], s.[CreatedAt], s.[UpdatedAt]
FROM ShopSphereDb.dbo.Notifications s;
PRINT 'Notifications: ' + CAST(@@ROWCOUNT AS varchar(10)) + ' rows';
SET IDENTITY_INSERT ShopSphere_NotificationDb.dbo.Notifications OFF;

COMMIT TRANSACTION;
PRINT 'Done. Start the services again.';
