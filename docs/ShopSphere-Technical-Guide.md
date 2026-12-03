---
title: "ShopSphere – Technical Guide"
subtitle: "How every part of the project works and how it is configured (Phases 0–10)"
date: "2 December 2026"
---

# 1. Big picture

ShopSphere is an e-commerce order management system.

- **Backend:** ASP.NET Core Web API on .NET 9, C#, Clean Architecture.
- **Frontend:** React + TypeScript, built with Vite.
- **Database:** SQL Server with Entity Framework Core 9.
- **Background jobs:** Hangfire (stored in SQL Server).
- **Cache:** `IDistributedCache` – Redis when configured, memory when not.

## 1.1 Clean Architecture (4 projects)

| Project | What is inside | References |
|---|---|---|
| ShopSphere.Domain | Entities (Product, Order, Payment...), enums, `BaseEntity`, `Roles`, `OrderStatusRules` | nothing |
| ShopSphere.Application | DTOs, interfaces (`IOrderService`...), FluentValidation validators, `ServiceResult`, `PagedResult` | Domain |
| ShopSphere.Infrastructure | `AppDbContext`, EF configurations, migrations, all services, Identity, Hangfire jobs, settings classes | Application, Domain |
| ShopSphere.API | Controllers, middleware, policies, `Program.cs`, appsettings | Application, Infrastructure |

**Rule:** inner layers never know outer layers. Example: `IPaymentGateway` lives in Application; the test gateway lives in Infrastructure. To change the gateway we change one line in DI.

## 1.2 Folders

- `src/` – the 4 backend projects
- `tests/ShopSphere.UnitTests`, `tests/ShopSphere.IntegrationTests`
- `shopsphere-ui/` – React app
- `tools/perf/` – performance measuring script and test data
- `PRD.md` (plan + progress tracker), `TESTING.md`, `CREDENTIALS.local.md` (not in Git)

# 2. Technology stack and versions

| Area | Technology | Version |
|---|---|---|
| Runtime | .NET SDK | 9.0.321 (net9.0) |
| ORM | EF Core SqlServer / Design | 9.0.23 |
| Identity | Microsoft.AspNetCore.Identity.EntityFrameworkCore | 9.0.23 |
| JWT | Microsoft.AspNetCore.Authentication.JwtBearer / System.IdentityModel.Tokens.Jwt | 9.0.23 / 8.23.0 |
| API docs | Swashbuckle.AspNetCore | 7.2.0 |
| Logging | Serilog.AspNetCore | 9.0.0 |
| Validation | FluentValidation (+ DependencyInjectionExtensions) | 12.2.0 |
| Cache | Microsoft.Extensions.Caching.StackExchangeRedis | 9.0.11 |
| Background jobs | Hangfire.AspNetCore + Hangfire.SqlServer | 1.8.25 |
| Tests | xUnit, Moq 4.21.0, EF Core Sqlite 9.0.23, Mvc.Testing 9.0.23, Xunit.SkippableFact 1.5.23 | |
| Frontend | React 19, TypeScript 7, Vite 8, react-router-dom, axios | |
| Frontend tests | Vitest 5.1.2, React Testing Library, jsdom | |

# 3. Configuration and secrets

## 3.1 Files

- `appsettings.json` – all settings with **empty** secrets (safe to push to Git).
- `appsettings.Development.json` – CORS for `http://localhost:5173`, frontend URL, seed emails, `EmailSettings:TestFailPrefix = "fail"`.
- `appsettings.Production.json` – empty secrets, Serilog level Warning.
- **User-secrets** (outside the project folder, only read in Development): connection string, JWT key, payment webhook secret, seed passwords. See them with `dotnet user-secrets list --project src/ShopSphere.API`.
- In production (Phase 11) secrets come from **environment variables** (`ConnectionStrings__SQLServerConn`, `JwtSettings__SecretKey`, ...). Two underscores = `:`.

## 3.2 Strongly typed settings (Options pattern)

Each section of appsettings is read into a C# class with `services.Configure<T>(section)`, and a class asks for `IOptions<T>` in its constructor.

| Section | Class | Used for |
|---|---|---|
| ConnectionStrings:SQLServerConn | – | SQL Server (database `ShopSphereDb`) |
| ConnectionStrings:Redis | – | Redis (empty = memory cache) |
| CorsSettings | CorsSettings | Allowed React origins |
| JwtSettings | JwtSettings | Issuer, Audience, SecretKey (≥ 32 chars), 15 min access, 7 days refresh |
| AppUrlSettings | AppUrlSettings | Frontend URL for links in emails |
| SeedSettings | SeedSettings | First Super Admin / Admin accounts |
| PaymentSettings | PaymentSettings | WebhookSecret (HMAC key) |
| EmailSettings | EmailSettings | SMTP host/port/user/password, From, AdminAlertEmail, TestFailPrefix |
| RateLimitSettings | RateLimitSettings | GeneralPermitPerMinute 600, AuthPermitPerMinute 10 |
| Serilog | – | Log levels and sinks |

# 4. Startup and the request pipeline (Program.cs)

1. A **bootstrap Serilog logger** is created first so startup errors are logged.
2. Services are registered, one method per layer: `AddApplication()`, `AddInfrastructure(config)`, `AddApiServices(config)`, `AddJwtAuthentication(config)`, `AddPerformanceServices(config)`.
3. `DbSeeder.SeedAsync` creates the 4 roles, the seed admin users, and (Development only) sample categories and products.
4. Middleware order (order matters):
   1. `ExceptionMiddleware` – catches every unhandled error
   2. `UseResponseCompression` – Brotli/Gzip
   3. `UseSerilogRequestLogging` – one log line per request
   4. Swagger (Development) / HTTPS redirect (Production)
   5. `UseStaticFiles` – product images from `wwwroot`
   6. `UseCors` – allow the React app (with credentials, for the refresh cookie)
   7. `UseRateLimiter` – 429 when too many requests
   8. `UseAuthentication` → `UseAuthorization`
   9. Hangfire dashboard `/hangfire` + recurring jobs
   10. `MapControllers`
5. `public partial class Program {}` at the end lets the test project start the API.

# 5. Database – SQL Server + EF Core

## 5.1 DbContext

`AppDbContext` inherits `IdentityDbContext<ApplicationUser, IdentityRole<int>, int>` (int keys). Identity tables are renamed to `Users`, `Roles`, `UserRoles`, ... . Table settings live in `Infrastructure/Configurations/*Configuration.cs` and are loaded with `ApplyConfigurationsFromAssembly`.

`SaveChangesAsync` is overridden: it fills `CreatedAt` for new rows and `UpdatedAt` for changed rows of every `BaseEntity`.

## 5.2 Migrations (in order)

InitialCreate → AddIdentityAndRefreshTokens → AddCatalog → AddCartAndStock → AddOrders → AddPayments → AddInventory → AddNotifications → AddPerformanceIndexes.

Commands:

```
dotnet ef migrations add <Name> -p src/ShopSphere.Infrastructure -s src/ShopSphere.API -o Persistence/Migrations
dotnet ef database update -p src/ShopSphere.Infrastructure -s src/ShopSphere.API
```

## 5.3 Important database features

- **Money:** `decimal(18,2)` (`HasPrecision(18,2)`) – never float.
- **Enums saved as text** (`HasConversion<string>()`) – e.g. order status "Pending".
- **Unique indexes:** product SKU, category name, order number, refresh token hash, payment event id, (UserId, IdempotencyKey) filtered on NOT NULL.
- **Soft delete:** `Product.IsDeleted` + **global query filter** `HasQueryFilter(p => !p.IsDeleted)`; `IgnoreQueryFilters()` where deleted rows are needed.
- **Optimistic concurrency:** `Product.RowVersion` (`IsRowVersion()`); a stale edit gets "changed by someone else, please reload".
- **Covering indexes (Phase 9):** Orders (Status, CreatedAt) INCLUDE (Total, Discount); Orders (CreatedAt) INCLUDE (Status, Total); OrderItems (OrderId) INCLUDE product columns.
- **Snapshots:** order items copy name, SKU and price; orders copy customer name/email and address text.

# 6. Logging and error handling

- **Serilog** writes to the console and to `src/ShopSphere.API/Logs/shopsphere-<date>.log` (daily file). Settings in the `Serilog` section. EF Core and ASP.NET logs are set to Warning to reduce noise.
- **ExceptionMiddleware** returns a clean `ProblemDetails` JSON (status 500, title, traceId). The real error message is shown only in Development. The full error goes to the log.

# 7. Authentication and authorization

## 7.1 ASP.NET Core Identity

`AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole<int>>().AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders()`.

Password rules: min 8 characters, upper case, lower case, digit, symbol. Unique email. Passwords are hashed by Identity. Reset-password token lifetime: 1 hour.

## 7.2 JWT access token

- Created in `TokenService` with HMAC-SHA256, claims `sub` (user id), `email`, `name`, `jti`, and one `role` claim per role. Lifetime 15 minutes.
- Validated by `AddJwtBearer` with `CreateTokenValidationParameters` (issuer, audience, key, lifetime, `ClockSkew = 0`). `MapInboundClaims = false`, `RoleClaimType = "role"`.

## 7.3 Refresh token (rotation)

- 64 random bytes. Only the **SHA-256 hash** is stored in `RefreshTokens`.
- Sent in an **HttpOnly, SameSite=Strict cookie** with `Path=/api/auth`, 7 days. JavaScript cannot read it.
- `POST /api/auth/refresh` gives a new access token **and** a new refresh token; the old one is revoked (`RevokedAt`, `ReplacedByTokenHash`). A used token returns 401.
- Logout revokes the token; reset password revokes all of the user's tokens.

## 7.4 Roles and policies

Roles: SuperAdmin, Admin, SupportAgent, Customer (new users = Customer).

| Policy | Roles |
|---|---|
| SuperAdminOnly | SuperAdmin |
| AdminOnly | SuperAdmin, Admin |
| StaffOnly | SuperAdmin, Admin, SupportAgent |
| CustomerOnly | Customer |

The backend always checks; hiding buttons in React is only for comfort.

# 8. Products, categories and images

- Categories have 2 levels (parent → subcategory), self-relation with `Restrict` delete. No delete – use Inactive.
- **FluentValidation** validators (`ProductRequestValidator`, `CategoryRequestValidator`) are registered with `AddValidatorsFromAssembly` and called in the controllers. Business rules (unique SKU, category exists) are in the services.
- List API: search (name/SKU), category (also subcategories), min/max price, sort (newest, price asc/desc, name), paging (max 50).
- **Images:** `IFileStorageService` → `LocalFileStorageService` saves to `wwwroot/uploads/products` with a new GUID name. Only jpg/jpeg/png/webp, max 2 MB. `wwwroot/uploads/` is in `.gitignore`. Azure Blob can replace it later with one DI line.
- Stock is set only when a product is created; after that only through Inventory → Adjust.

# 9. Cart

- One cart per customer; `CartItems` store product + quantity only (**no price**).
- `CartService.BuildCartDto` is the only place totals are calculated, always with prices from the database.
- Rules: quantity 1–10, max 10 per product, quantity ≤ stock, product must be active.
- Shipping ₹49 below ₹999, free above. Discount 5% from ₹10,000. Unavailable items are not counted.

# 10. Orders

- **Idempotency:** the checkout page creates one `Idempotency-Key` (GUID). Same key = same order. A unique index (UserId, IdempotencyKey) is the safety net for two requests at the same moment.
- **One database transaction:** take stock (atomic SQL) → save order + items + history → order number → stock history → empty cart → commit. Any failure = rollback.
- **Order number:** `SS-yyyyMMdd-000001` (made from the order Id after the first save).
- **Status rules:** `OrderStatusRules` dictionary (Pending → Confirmed / Cancelled / PaymentFailed, ...). The API returns `allowedNextStatuses` so the admin UI shows only valid choices. Every change is saved in `OrderStatusHistory`.
- Customers can cancel only Pending/Confirmed; admins at any allowed step; support agents change status but cannot cancel. Cancelled/PaymentFailed gives the stock back.

# 11. Payments

- **`IPaymentGateway`** abstraction. Now: `TestPaymentGateway` (singleton, in memory) that behaves like Razorpay/Stripe test mode. A real gateway = a new class + one DI line.
- **Cash on Delivery:** order Confirmed at once; payment becomes Succeeded when the order is Delivered.
- **Online:** initiate → gateway order id → Test Bank page (Pay / Fail) → gateway sends a **signed webhook** → backend confirms. The frontend never marks an order as paid.
- **Webhook security:** `X-Signature` = HMAC-SHA256(body, `PaymentSettings:WebhookSecret`), compared with `CryptographicOperations.FixedTimeEquals`. Wrong/missing signature = 401.
- **Duplicates:** every event is saved in `PaymentEvents` with a unique `EventId`; repeats are ignored.
- **Reconciliation:** amount from gateway must equal the order total (else Failed, "needs manual check"); staff "Check with gateway" fixes lost webhooks.
- **Refund:** admin only, online + Succeeded + order Cancelled/Returned. No card data is ever stored.
- The test-gateway endpoint works only in Development.

# 12. Inventory

- `InventoryService` is the only place stock changes.
- **Atomic update:** `UPDATE Products SET StockQuantity = StockQuantity - @qty WHERE Id = @id AND IsActive = 1 AND StockQuantity >= @qty` (EF `ExecuteUpdateAsync`). SQL Server row locks make it safe when two buyers come at the same moment; stock never goes below 0.
- Every change writes `InventoryTransactions` (InitialStock, OrderPlaced, OrderReleased, AdminAdjustment, with stock after).
- **Reservation expiry:** `Order.ReservationExpiresAt` = 30 minutes; a Hangfire job cancels unpaid Pending orders and gives the stock back.
- Low stock limit per product (default 5), shown on the dashboard and inventory page.

# 13. Background jobs – Hangfire (and why not RabbitMQ)

## 13.1 How Hangfire is configured

In `Infrastructure/DependencyInjection.cs`:

```
services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(connectionString));
services.AddHangfireServer();
```

- **Storage:** the same SQL Server database, schema `HangFire` (11 tables, created automatically). Jobs survive an API restart.
- **Server:** worker threads inside our API process run the jobs.
- **Fire-and-forget jobs:** `IBackgroundJobClient.Enqueue<NotificationJob>(job => job.SendAsync(id))`.
- **Retry policy:** `[AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 10, 30, 60 })]` on `NotificationJob.SendAsync`.
- **Recurring jobs** (in Program.cs with `IRecurringJobManager`):
  - `cancel-expired-orders` – every minute (`ReservationExpiryJob`)
  - `abandoned-cart-reminders` – every hour (`AbandonedCartJob`)
- **Dashboard** `/hangfire`, admin only: React calls `POST /api/admin/hangfire-access`, which copies the admin JWT into a 15-minute HttpOnly cookie for path `/hangfire`; `HangfireDashboardAuthFilter` validates it and checks the role.

## 13.2 RabbitMQ – not used

RabbitMQ is **not part of this project**. It is a message broker (a separate server that passes messages between services). ShopSphere is one API, and its background work (emails, timed jobs) only needs a reliable job queue with retries, a dashboard and a schedule. Hangfire gives all of that using the SQL Server we already have, with no extra server to run. RabbitMQ (or Azure Service Bus) would make sense later if the system is split into several services that must send events to each other (for example a separate Inventory service listening to "OrderPlaced").

# 14. Notifications and email

- `NotificationService.QueueEmailAsync` saves a `Notifications` row (Pending) and enqueues the Hangfire job. It is called only **after** the main data is committed.
- `NotificationJob` sends it, sets Sent/Failed, counts attempts, saves the last error, and re-throws so Hangfire retries.
- **Email sender (`IEmailService`):** `LogEmailService` (default – writes the email to the log) or `SmtpEmailService` when `EmailSettings:SmtpHost` is set (no code change).
- Emails: order placed, confirmed, shipped, delivered, cancelled, password reset, low stock (only when the limit is crossed), abandoned cart (24 h, once).
- `TestFailPrefix = "fail"` (Development): emails to fail@... fail on purpose, to see retries.

# 15. Caching – Redis configuration

## 15.1 How it is configured

In `Infrastructure/DependencyInjection.cs`:

```
string? redisConnection = configuration.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redisConnection))
{
    services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConnection;   // e.g. "localhost:6379"
        options.InstanceName = "ShopSphere:";      // prefix for every key
    });
}
else
{
    services.AddDistributedMemoryCache();
}
```

All code uses only **`IDistributedCache`**, so it works the same with Redis or memory. **Right now Redis is not installed**, so the memory cache is used. To turn Redis on: run Redis (for example `docker run -d -p 6379:6379 redis` in Phase 11) and set `ConnectionStrings:Redis` = `localhost:6379` (user-secret or environment variable `ConnectionStrings__Redis`). Restart the API.

## 15.2 What is cached

| Data | Key | Time | Cleared when |
|---|---|---|---|
| Product details (customer) | `product:{id}` | 10 min | product, image or stock change |
| Active categories | `categories:active` | 30 min | category create/update |
| Product lists (customer) | `products:list:{version}:{filters}` | 60 s | version bump on any product/category/stock change |

**Version key (`CatalogCache`):** there are thousands of possible list URLs, so we cannot delete them one by one. Instead every list key contains a version number; any change sets a new version, so new requests never read old lists, and old entries just expire.

# 16. Performance (Phase 9)

- **Response compression:** Brotli + Gzip, level Fastest, also for HTTPS.
- **Rate limiting** (`AddRateLimiter`): global fixed window 600 requests/min per IP; policy `auth` 10/min per IP on login, register, forgot and reset password; webhook excluded (`[DisableRateLimiting]`); answer 429 with a JSON message and `Retry-After`.
- Query fixes: dashboard uses 1 `GROUP BY Status` query instead of 5; sales report has no sub-query per order; N+1 removed in the users list.
- Paging on all growing lists; `AsNoTracking` for read-only queries.

| Endpoint (20k products, 50k orders) | Before | After |
|---|---|---|
| Product search "Phone" | 229 ms | 15 ms |
| Sales report by month | 752 ms | 183 ms |
| Admin dashboard | 466 ms | 270 ms |
| Product report size | 853 KB | 118 KB sent |

Measured with `tools/perf/measure.py` on the separate database `ShopSphereDb_Perf`.

# 17. Dashboard and reports

- `ReportService` does all maths in SQL (GROUP BY / SUM / COUNT).
- Revenue = orders in Confirmed, Processing, Shipped, Delivered.
- Reports: sales (day/month), products, customers, inventory, order status – all with one shape (title, typed columns, rows) and a date filter (default last 30 days, UTC).
- CSV export with UTF-8 BOM (for Excel), quotes escaped, and a guard against Excel formula injection.

# 18. API documentation, CORS and static files

- **Swagger** (Development only) at `/swagger`, with an **Authorize** button for the JWT.
- **CORS** policy `ReactAppPolicy`: origins from `CorsSettings`, any header/method, **AllowCredentials** (needed for the refresh cookie).
- **Static files** from `wwwroot` (product images).

# 19. Frontend (React + TypeScript)

- **Vite** dev server on port 5173; `.env` has `VITE_API_BASE_URL=http://localhost:5031` (`.env.example` is committed, `.env` is not).
- **Folders:** `api/` (axios calls), `components/` (Button, Input, Loader, Pagination, StatusBadge...), `features/` (auth, products, cart, checkout, orders, payments, admin, account), `layouts/` (Customer, Admin), `routes/` (AppRoutes, ProtectedRoute), `types/`, `utils/`.
- **apiClient (axios):** base URL from `.env`, `withCredentials: true`; request interceptor adds `Authorization: Bearer`; response interceptor refreshes the token once on 401 and retries (only one refresh at a time).
- **Access token only in memory** (`tokenStore.ts`), never in localStorage. On page reload `AuthProvider` calls `/api/auth/refresh` with the cookie.
- **ProtectedRoute** redirects to `/login` or `/access-denied` by role.
- Checkout makes one `Idempotency-Key` with `crypto.randomUUID()`.
- Dashboard chart is plain HTML/CSS bars with hover tooltip and "Show as table".

# 20. Testing (Phase 10)

| Kind | Count | How |
|---|---|---|
| Backend unit | 47 | xUnit + Moq + SQLite in-memory (`TestDb`, `SqliteAppDbContext`) |
| Backend integration | 15 | `WebApplicationFactory<Program>` on `ShopSphereDb_ApiTests` + concurrency tests on `ShopSphereDb_Tests` |
| Frontend | 24 | Vitest + React Testing Library + jsdom |

Integration tests read the connection string from user-secrets on your PC, or from `SHOPSPHERE_TEST_DB` (with `{db}`) in CI; without one they are skipped. Details in `TESTING.md`.

# 21. Main API endpoints

| Area | Endpoints |
|---|---|
| Auth | POST /api/auth/register, login, refresh, logout, forgot-password, reset-password |
| Users | GET/PUT /api/users/me, PUT /api/users/me/password |
| Admin | GET /api/admin/users, PUT /api/admin/users/{id}/role, GET /api/admin/notifications, POST .../resend, POST /api/admin/hangfire-access |
| Catalog | GET /api/products, /api/products/{id}, /api/categories; admin: /manage, POST/PUT/DELETE, images |
| Cart | GET/DELETE /api/cart, POST/PUT/DELETE /api/cart/items |
| Addresses | GET/POST/PUT/DELETE /api/addresses |
| Orders | POST/GET /api/orders, GET /api/orders/{id}, POST /{id}/cancel; staff: /manage, PUT /{id}/status |
| Payments | POST /api/payments/initiate, GET /order/{id}, POST /webhook, /test-gateway/complete, /{id}/verify, /{id}/refund |
| Inventory | GET /api/inventory, /report, /{id}/history; POST /{id}/adjust; PUT /{id}/threshold |
| Reports | GET /api/admin/dashboard, /api/admin/reports/{type}, /reports/{type}/export |
| Health | GET /api/health |

# 22. Not done yet / next steps

- **Phase 11 (by you):** Docker, Docker Compose (API, UI, SQL Server, Redis), GitHub Actions CI/CD, Azure deployment, secrets in GitHub/Azure, health checks, Application Insights.
- **Redis:** code ready, server not installed yet.
- **RabbitMQ:** not used (see 13.2).
- **Real email:** add SMTP settings. **Real payment gateway:** write `RazorpayGateway : IPaymentGateway`.
- **Phase 12:** final documentation and interview preparation.
