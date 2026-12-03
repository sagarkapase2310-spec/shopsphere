-- Test data for the performance check (Phase 9). Run ONLY on ShopSphereDb_Perf.
-- Needs: the API started once on this database (roles + sample categories),
--        and a registered customer perf@test.com.
SET NOCOUNT ON;

IF DB_NAME() <> 'ShopSphereDb_Perf'
BEGIN
    RAISERROR('Run this script only on ShopSphereDb_Perf!', 16, 1);
    RETURN;
END

DECLARE @cat INT = (SELECT TOP 1 Id FROM Categories WHERE Name = 'Mobiles');
DECLARE @cat2 INT = (SELECT TOP 1 Id FROM Categories WHERE Name = 'Laptops');

-- 20,000 products (every 10th is inactive, every 7th has "Phone" in the name)
WITH n AS (SELECT TOP 20000 ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i FROM sys.all_objects a CROSS JOIN sys.all_objects b)
INSERT INTO Products (Name, Description, Sku, Price, StockQuantity, LowStockThreshold, IsActive, IsDeleted, CategoryId, CreatedAt)
SELECT CONCAT('Perf Product ', i, CASE WHEN i % 7 = 0 THEN ' Phone' ELSE ' Item' END), 'Bulk test product', CONCAT('PERF-', i),
       100 + (i % 5000) * 3, 50, 5, CASE WHEN i % 10 = 0 THEN 0 ELSE 1 END, 0,
       CASE WHEN i % 2 = 0 THEN @cat ELSE @cat2 END, DATEADD(minute, -i, SYSUTCDATETIME())
FROM n;

DECLARE @user INT = (SELECT Id FROM Users WHERE Email = 'perf@test.com');
DECLARE @firstProduct INT = (SELECT MIN(Id) FROM Products WHERE Sku LIKE 'PERF-%');

-- 50,000 orders spread over the last year, different statuses
WITH n AS (SELECT TOP 50000 ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i FROM sys.all_objects a CROSS JOIN sys.all_objects b)
INSERT INTO Orders (OrderNumber, UserId, CustomerName, CustomerEmail, Status, Subtotal, Discount, ShippingFee, Total,
                    ShippingName, ShippingPhone, ShippingAddress, BillingName, BillingPhone, BillingAddress, CreatedAt)
SELECT CONCAT('PERF-', i), @user, 'Perf User', 'perf@test.com',
       CASE i % 6 WHEN 0 THEN 'Pending' WHEN 1 THEN 'Confirmed' WHEN 2 THEN 'Shipped' WHEN 3 THEN 'Delivered' WHEN 4 THEN 'Cancelled' ELSE 'Delivered' END,
       500 + (i % 900), 0, 0, 500 + (i % 900),
       'Perf User', '9999999999', 'Test address', 'Perf User', '9999999999', 'Test address',
       DATEADD(hour, -(i % 8760), SYSUTCDATETIME())
FROM n;

-- one item per order
INSERT INTO OrderItems (OrderId, ProductId, ProductName, Sku, UnitPrice, Quantity, LineTotal, CreatedAt)
SELECT o.Id, @firstProduct + (o.Id % 20000), CONCAT('Perf Product ', o.Id % 20000), CONCAT('PERF-', o.Id % 20000),
       o.Total, 1, o.Total, o.CreatedAt
FROM Orders o
WHERE o.OrderNumber LIKE 'PERF-%';

UPDATE STATISTICS Products;
UPDATE STATISTICS Orders;
UPDATE STATISTICS OrderItems;

SELECT 'products ' + CAST((SELECT COUNT(*) FROM Products) AS varchar)
     + ', orders ' + CAST((SELECT COUNT(*) FROM Orders) AS varchar)
     + ', items ' + CAST((SELECT COUNT(*) FROM OrderItems) AS varchar) AS Result;
