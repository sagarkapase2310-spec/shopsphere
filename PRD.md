# ShopSphere – E-Commerce Order Management System

**Product Requirements Document (PRD)**

| Item | Value |
|---|---|
| Version | 1.0 |
| Status | Initial PRD – ready for Phase 0 |
| Project type | Full-stack e-commerce order management system |
| Frontend | React + TypeScript (Vite) |
| Backend | ASP.NET Core Web API (.NET 9) |
| Database | SQL Server |
| Architecture | Clean Architecture |
| Target audience | Developer with about 4 years of .NET experience |
| Target duration | 10–12 weeks |

---

## 📍 Progress Tracker (Where are we?)

> Update this section after every finished step. A new session should read this first.

**Current phase:** Phase 1 – Authentication
**Current step:** Phase 1 code done by Claude – user to run and debug it. Next: user sets up GitHub, then CI/CD and deployment (Claude guides only)
**Last updated:** 2026-12-01

| Phase | Status |
|---|---|
| Phase 0 – Foundation | ✅ Done |
| Phase 1 – Authentication | 🟢 Code done – user testing |
| Phase 2 – Products and Categories | ⬜ Not started |
| Phase 3 – Shopping Cart | ⬜ Not started |
| Phase 4 – Checkout and Orders | ⬜ Not started |
| Phase 5 – Payments | ⬜ Not started |
| Phase 6 – Inventory | ⬜ Not started |
| Phase 7 – Notifications | ⬜ Not started |
| Phase 8 – Dashboard and Reports | ⬜ Not started |
| Phase 9 – Performance | ⬜ Not started |
| Phase 10 – Testing | ⬜ Not started |
| Phase 11 – Docker and Azure | ⬜ Not started |
| Phase 12 – Documentation | ⬜ Not started |

**Done log**

| Date | What was done |
|---|---|
| 2026-12-01 | PRD created |
| 2026-12-01 | Decided to use .NET 9 (already installed) instead of .NET 10 |
| 2026-12-01 | Tools checked: .NET SDK 9.0.321, Node v24.12, npm 11.6, Git 2.55, SQL Server (MSSQLSERVER) running |
| 2026-12-01 | Claude set up the skeleton (user asked): `ShopSphere.sln`, `.gitignore`, 4 src projects + 2 test projects (net9.0), project references, solution folders `src` / `tests`, Class1.cs removed, `dotnet build` = 0 errors |
| 2026-12-01 | Empty Clean Architecture folders created in each project (as in section 4.1) |
| 2026-12-01 | React app `shopsphere-ui` created with Vite (react-ts), `npm install` done, feature folders created (as in section 4.2), `npm run build` OK |
| 2026-12-01 | Working style changed: Claude writes simple code phase by phase, user debugs. User does GitHub, CI/CD and deployment by hand after Phase 1 (Claude only guides) |
| 2026-12-01 | Phase 0 backend: DI per layer, EF Core + SQL Server (DB `ShopSphereDb`, migration `InitialCreate` applied), Swagger (Swashbuckle 7.2.0), ExceptionMiddleware (ProblemDetails), Serilog (console + `Logs/` file), `CorsSettings` options, appsettings Dev/Prod, CORS for http://localhost:5173, `GET /api/health` + `/api/health/error` – all tested OK |
| 2026-12-01 | Phase 0 frontend: React Router, axios `apiClient`, Button/Input/Loader/ErrorMessage, CustomerLayout + AdminLayout, `.env` with `VITE_API_BASE_URL`, Home page shows API health – build OK |
| 2026-12-01 | Phase 1 backend: ASP.NET Core Identity (int keys, tables Users/Roles/UserRoles/...), JWT access token (15 min), refresh token (7 days, SHA-256 hash in `RefreshTokens` table, HttpOnly SameSite=Strict cookie on `/api/auth`), rotation + revoke, forgot/reset password (link written to log by `LogEmailService`), password rules, policies SuperAdminOnly/AdminOnly/StaffOnly/CustomerOnly, `/api/users/me` (GET/PUT/password), `/api/admin/ping`, `/api/admin/users` + role change (SuperAdmin), seeding of 4 roles + superadmin/admin users. Migration `AddIdentityAndRefreshTokens` applied. All endpoints tested with curl (401/403, rotation reuse = 401, reset token single use) |
| 2026-12-01 | Phase 1 frontend: AuthProvider (access token in memory, silent refresh on page load), axios interceptors (Bearer header, auto refresh on 401, one shared refresh call), ProtectedRoute with roles, Login/Register/Forgot/Reset/Profile pages, Admin Users page (SuperAdmin), Access denied page. Build OK |

**Decisions**

- .NET 9 is used. Microsoft NuGet packages must be 9.x.
- Working style (changed 2026-12-01): Claude writes the code phase by phase in simple style; the developer runs and debugs each phase before the next one starts.
- GitHub, CI/CD, Docker and deployment: the developer does these by hand to learn; Claude only guides. Nothing is deployed by Claude.
- Local database name: `ShopSphereDb` (connection string key `SQLServerConn`).
- Phase 1 keeps the code simple: plain service classes (`IAuthService`, `IUserService`) instead of MediatR, and DataAnnotations instead of FluentValidation. MediatR/FluentValidation can be added later if wanted.
- Each user has one role. New sign-ups get `Customer`. Dev seed logins: superadmin@shopsphere.com and admin@shopsphere.com (passwords are in user-secrets, not in Git).
- Logout works without a valid access token (it only needs the refresh cookie).

---

## Table of Contents

1. [Project Overview](#1-project-overview)
2. [Technology Stack](#2-technology-stack)
3. [User Roles and Permissions](#3-user-roles-and-permissions)
4. [Solution Structure](#4-solution-structure)
5. [Development Phases](#5-development-phases)
6. [Functional Requirements Summary](#6-functional-requirements-summary)
7. [Non-Functional Requirements](#7-non-functional-requirements)
8. [Initial Database Entities](#8-initial-database-entities)
9. [API Endpoint Plan](#9-api-endpoint-plan)
10. [Development Timeline](#10-development-timeline)
11. [Development Approach](#11-development-approach)
12. [Development Environment](#12-development-environment)
13. [Project Completion Checklist](#13-project-completion-checklist)
14. [Out of Scope for Version 1](#14-out-of-scope-for-version-1)

---

## 1. Project Overview

### 1.1 Product Vision

ShopSphere is an enterprise-style e-commerce order management platform.

- **Customers** can browse products, manage a shopping cart, place orders, pay, and track deliveries.
- **Administrators** can manage products, categories, inventory, orders, customers, and business reports.

The main goal is to build a production-style application that shows real-world software engineering practices.

### 1.2 Project Objectives

1. Build a complete full-stack application.
2. Use Clean Architecture.
3. Show advanced C# and ASP.NET Core concepts.
4. Add secure authentication and authorization.
5. Design an optimized SQL Server database.
6. Build real-world business workflows.
7. Add Redis caching.
8. Add background processing.
9. Write unit and integration tests.
10. Containerize and deploy the application.
11. Prepare the project for technical interviews.

### 1.3 Success Measures

| Measure | Target |
|---|---|
| All "Must Have" modules | Working and tested |
| Automated tests | All passing in CI |
| Concurrency scenario (Phase 6) | Proven by a test |
| Caching benefit (Phase 9) | Measured before and after |
| Deployment | Live frontend, backend and database |
| Interview prep | 25+ technical decisions explained |

---

## 2. Technology Stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core Web API |
| Framework | .NET 9 (use 9.x versions of Microsoft NuGet packages) |
| Language | C# |
| Frontend | React |
| Frontend language | TypeScript |
| Frontend build tool | Vite |
| Database | SQL Server |
| ORM | Entity Framework Core |
| Authentication | ASP.NET Core Identity + JWT |
| Authorization | Role-based access control (RBAC) + policies |
| Architecture | Clean Architecture |
| Mediator | MediatR (CQRS style) |
| Validation | FluentValidation |
| Caching | Redis |
| Logging | Serilog |
| Background jobs | Hangfire |
| Backend testing | xUnit, Moq, WebApplicationFactory |
| Frontend testing | Vitest, React Testing Library |
| API documentation | Swagger / OpenAPI (Swashbuckle.AspNetCore, added manually; .NET 9 templates do not include it) |
| Containerization | Docker, Docker Compose |
| Cloud | Microsoft Azure |
| CI/CD | GitHub Actions |
| Version control | Git and GitHub |

---

## 3. User Roles and Permissions

| Role | Responsibilities |
|---|---|
| Super Admin | Full system management, including managing admins and roles |
| Admin | Products, categories, inventory, orders and reports |
| Customer | Browse products, buy, and track own orders |
| Support Agent | View customers and orders, help with order issues |

### 3.1 Permission Matrix

| Action | Super Admin | Admin | Support Agent | Customer |
|---|:-:|:-:|:-:|:-:|
| Manage users and roles | ✅ | ❌ | ❌ | ❌ |
| Manage products and categories | ✅ | ✅ | ❌ | ❌ |
| Adjust inventory | ✅ | ✅ | ❌ | ❌ |
| View all orders | ✅ | ✅ | ✅ | ❌ |
| Change order status | ✅ | ✅ | ✅ (limited) | ❌ |
| View reports and dashboard | ✅ | ✅ | ❌ | ❌ |
| Browse products | ✅ | ✅ | ✅ | ✅ |
| Manage own cart and orders | ❌ | ❌ | ❌ | ✅ |

> **Rule:** All permissions must be checked by the **backend**. Hiding a button in React is not security.

---

## 4. Solution Structure

### 4.1 Backend (Clean Architecture)

```text
ShopSphere/
├── src/
│   ├── ShopSphere.API/              → Controllers, Middleware, Extensions, Program.cs
│   ├── ShopSphere.Application/      → Features (commands/queries), Interfaces, DTOs, Validators, Behaviors
│   ├── ShopSphere.Domain/           → Entities, Enums, Common (base entity, value objects)
│   └── ShopSphere.Infrastructure/   → Persistence (DbContext, migrations), Repositories, Services, Configurations
└── tests/
    ├── ShopSphere.UnitTests/
    └── ShopSphere.IntegrationTests/
```

**Dependency rule (arrows point to what a project references):**

```text
API ──► Application ──► Domain
 │                        ▲
 └──► Infrastructure ─────┘
      (Infrastructure also references Application to implement its interfaces)
```

- **Domain** references nothing.
- **Application** references only Domain.
- **Infrastructure** references Application and Domain.
- **API** references Application and Infrastructure (only for DI setup).

### 4.2 Frontend

```text
shopsphere-ui/
├── src/
│   ├── api/          → Axios/fetch client, interceptors, endpoint functions
│   ├── assets/
│   ├── components/   → Reusable UI components
│   ├── features/
│   │   ├── auth/
│   │   ├── products/
│   │   ├── cart/
│   │   ├── orders/
│   │   ├── inventory/
│   │   └── admin/
│   ├── hooks/
│   ├── layouts/      → CustomerLayout, AdminLayout
│   ├── routes/       → Route config, ProtectedRoute
│   ├── types/
│   └── utils/
├── .env
└── package.json
```

---

## 5. Development Phases

Each phase has an **objective**, **requirements**, and **acceptance criteria**. A phase is "done" only when its acceptance criteria pass.

---

### Phase 0 – Project Foundation and Architecture

**Objective:** Set up the development environment and the application architecture.

**Backend tasks**

- [x] Create the ASP.NET Core Web API solution.
- [x] Create the four Clean Architecture projects and set references.
- [x] Configure dependency injection (one extension method per layer).
- [x] Configure Entity Framework Core with SQL Server.
- [x] Configure Swagger / OpenAPI.
- [x] Add global exception handling middleware (returns `ProblemDetails`).
- [x] Configure Serilog (console + file).
- [x] Configure `appsettings.json` and strongly typed options.
- [x] Configure Development and Production environments.
- [x] Configure CORS for the React app.

**Frontend tasks**

- [x] Create the React + TypeScript app (Vite).
- [x] Configure React Router.
- [x] Configure the API client.
- [x] Create base reusable components (Button, Input, Loader, etc.).
- [x] Create Customer layout and Admin layout.
- [x] Configure environment variables (`VITE_API_BASE_URL`).

**Acceptance criteria**

- Backend and frontend run on their own.
- React calls a test endpoint (for example `/api/health`) and shows the result.
- An unhandled exception returns a clean JSON error, not a stack trace.
- Logs are written by Serilog.

---

### Phase 1 – Authentication and Authorization

**Objective:** Add secure login and role management.

**Functional requirements**

- Customer registration
- Login and logout
- Password hashing
- JWT access token creation
- Refresh token rotation
- Forgot password and reset password
- Role-based authorization
- User profile management
- Protected React routes

**Technical requirements**

- ASP.NET Core Identity
- JWT Bearer authentication
- Refresh tokens stored in the database (hashed)
- Token revocation
- Authorization policies
- Password strength rules
- Authentication middleware

**Token rules**

| Token | Lifetime (suggested) | Stored where |
|---|---|---|
| Access token | 15 minutes | Frontend memory |
| Refresh token | 7 days | Database + HttpOnly cookie |

**Acceptance criteria**

- Customers cannot call admin APIs (returns `403`).
- Admins can use admin features.
- An expired access token can be renewed with a valid refresh token.
- A used or revoked refresh token cannot be used again.
- Passwords are never stored in plain text.

---

### Phase 2 – Product and Category Management

**Objective:** Build the product catalog.

**Admin features**

- Add, update, and delete/deactivate products (soft delete)
- Create categories and subcategories
- Upload product images
- Manage price, description, SKU, and status

**Customer features**

- View products
- Search products
- Filter by category
- Sort by price
- View product details

**Technical requirements**

- EF Core relationships (Category ↔ Subcategory, Product ↔ Images)
- DTO mapping
- FluentValidation
- Pagination, filtering and sorting
- Image storage abstraction (`IFileStorageService`: local now, Azure Blob later)
- Redis caching for product lists and details

**Acceptance criteria**

- Only admins can change products.
- Customers see only active products.
- Product lists support pagination and filtering.
- Invalid product data is rejected with clear validation messages.
- SKU is unique.

---

### Phase 3 – Shopping Cart

**Objective:** Let customers manage products before checkout.

**Features**

- Add, remove, and update items
- View cart
- Calculate subtotal, discounts, and shipping
- Check available stock

**Business rules**

- Quantity must be greater than zero.
- Cart items must point to active products.
- Prices are always recalculated on the backend.
- Stock is checked again at checkout.

**Acceptance criteria**

- Cart totals come from the backend.
- Customers cannot change prices from the frontend request.
- Invalid quantities are rejected.

---

### Phase 4 – Checkout and Order Management

**Objective:** Build the main order workflow.

**Features**

- Select shipping and billing address
- Order summary
- Create order and show confirmation
- Order history and order details
- Cancel order
- Track order status

**Order status flow**

```text
Pending ──► Confirmed ──► Processing ──► Shipped ──► Delivered
   │            │             │                          │
   ▼            ▼             ▼                          ▼
Payment     Cancelled     Cancelled              Return Requested
Failed                                                   │
                                                         ▼
                                                     Returned ──► Refunded
```

**Allowed status changes**

| From | Allowed to |
|---|---|
| Pending | Confirmed, Cancelled, Payment Failed |
| Confirmed | Processing, Cancelled |
| Processing | Shipped, Cancelled |
| Shipped | Delivered |
| Delivered | Return Requested |
| Return Requested | Returned |
| Returned | Refunded |

Any other change must be rejected.

**Technical requirements**

- Database transactions
- Unique order number generation (for example `SS-20261201-000123`)
- Order item snapshots
- Inventory validation
- Concurrency handling
- Idempotency for order creation (`Idempotency-Key` header)
- Order status change validation

**Key business rule**

> An order must save the product **name, SKU and price at the time of purchase**. Later product changes must not change old orders.

**Acceptance criteria**

- Sending the same order request twice (same idempotency key) creates only one order.
- Invalid status changes are rejected.
- Cancelling an order releases its reserved stock.

---

### Phase 5 – Payment Integration

**Objective:** Build a realistic payment flow.

**Features**

- Cash on Delivery
- Online payment with a sandbox gateway (for example Razorpay or Stripe test mode)
- Payment start, confirmation, and failure handling
- Payment status tracking
- Refund workflow

**Technical requirements**

- Payment gateway abstraction (`IPaymentGateway`)
- Secure webhook signature check
- Idempotent payment processing
- Payment transaction records
- Payment reconciliation

**Acceptance criteria**

- An order is never marked paid just because the frontend says so.
- Payment is confirmed by the backend (webhook or server-side check).
- Duplicate webhook calls do not create duplicate transactions.
- Card details are never stored.

---

### Phase 6 – Inventory Management

**Objective:** Build reliable stock management.

**Features**

- Stock updates, reservation, and release
- Low-stock alerts
- Inventory transaction history
- Stock adjustments by admins
- Inventory reports

**Key business scenario**

> A product has **10** units. Two customers try to buy **7** units each **at the same time**.
> Only **one** of them can reserve the stock. The other must get a clear "not enough stock" error.

**Technical concepts**

- Optimistic concurrency (`RowVersion`)
- Database transactions
- Atomic stock updates
- Inventory movement records
- Reservation expiry (release stock if payment is not done in time)

**Acceptance criteria**

- An automated test proves the scenario above.
- Stock never goes below zero.
- Every stock change has a matching inventory transaction record.

---

### Phase 7 – Notifications and Background Processing

**Objective:** Automate business tasks.

**Features**

- Order confirmation emails
- Payment confirmation emails
- Shipping notifications
- Low-stock alerts
- Password reset emails
- Abandoned cart reminders

**Technologies**

- Hangfire
- Email service abstraction (`IEmailService`)
- Background jobs and recurring jobs
- Retry policies
- Job monitoring (Hangfire dashboard, admin only)

**Example workflow**

```text
Customer places order
        │
        ▼
Order saved successfully
        │
        ▼
Notification job created
        │
        ▼
Background worker runs job
        │
        ▼
Confirmation email sent
```

**Acceptance criteria**

- The order API does not wait for the email to be sent.
- A failed email job is retried.
- Every notification is saved in the `Notifications` table.

---

### Phase 8 – Admin Dashboard and Reports

**Objective:** Give admins business performance data.

**Dashboard metrics**

- Total revenue
- Total, pending, delivered, and cancelled orders
- Total customers
- Best-selling products
- Low-stock products
- Monthly sales

**Reports**

- Daily and monthly sales report
- Product performance report
- Customer purchase history
- Inventory report
- Order status report

**Technical concepts**

- SQL aggregation, grouping, and filtering
- Optimized database queries
- Reporting APIs
- Export to Excel or CSV

**Acceptance criteria**

- Dashboard numbers match the database.
- Reports can be filtered by date range.
- Reports can be exported.

---

### Phase 9 – Performance Optimization

**Objective:** Make the application faster and more scalable.

**Tasks**

- Redis caching (with cache invalidation on updates)
- Database indexes
- Optimized LINQ queries
- `AsNoTracking` for read-only queries
- Pagination everywhere lists are returned
- Response compression where useful
- Async database calls
- Rate limiting
- Small, focused response DTOs

**Rule:** Measure performance **before and after** each change and record the results.

| Change | Before | After | Notes |
|---|---|---|---|
| _example: product list cached_ | _— ms_ | _— ms_ | |

---

### Phase 10 – Testing and Quality Assurance

**Objective:** Make sure the application is reliable.

**Testing tools**

| Testing type | Tool |
|---|---|
| Unit testing | xUnit |
| Mocking | Moq |
| API integration testing | WebApplicationFactory |
| Frontend testing | Vitest |
| Component testing | React Testing Library |
| API docs / manual testing | Swagger, Postman |

**Important test scenarios**

| # | Scenario | Type |
|---|---|---|
| 1 | Valid and invalid login | Integration |
| 2 | Unauthorized API access | Integration |
| 3 | Product creation | Unit + Integration |
| 4 | Invalid product data | Unit |
| 5 | Cart quantity updates | Unit |
| 6 | Not enough inventory | Unit |
| 7 | Duplicate order requests | Integration |
| 8 | Payment failure | Unit |
| 9 | Duplicate payment webhook | Integration |
| 10 | Order cancellation | Unit + Integration |
| 11 | Concurrent stock updates | Integration |

---

### Phase 11 – Docker, CI/CD and Azure Deployment

**Objective:** Deploy the application in a production-style way.

**Tasks**

- [ ] Backend Dockerfile
- [ ] Frontend Dockerfile
- [ ] Docker Compose (API, UI, SQL Server, Redis)
- [ ] GitHub Actions pipeline
- [ ] Run automated tests in CI
- [ ] Build application images
- [ ] Deploy backend and frontend
- [ ] Set up Azure SQL and Azure App Service
- [ ] Configure environment variables and secrets (no secrets in Git)
- [ ] Add health checks
- [ ] Add application monitoring (Application Insights)

**Deliverable:** A deployed application with a working frontend, backend, and database.

---

### Phase 12 – Interview Preparation and Documentation

**Objective:** Prepare the project for technical interviews.

**Documentation**

- Architecture diagram
- Entity Relationship Diagram (ERD)
- API documentation
- Database schema documentation
- README
- Deployment guide
- Postman collection
- Unit test report
- Business workflow diagrams
- Performance measurement notes

**Interview preparation**

Prepare clear explanations for at least **25 technical decisions and real-world scenarios** (for example: why Clean Architecture, why refresh token rotation, how the stock race condition is solved, why order snapshots).

---

## 6. Functional Requirements Summary

| Module | Priority | Phase |
|---|---|---|
| Authentication | Must Have | 1 |
| Product Management | Must Have | 2 |
| Shopping Cart | Must Have | 3 |
| Order Management | Must Have | 4 |
| Payment Integration | Must Have | 5 |
| Inventory Management | Must Have | 6 |
| Notifications | Should Have | 7 |
| Admin Dashboard | Should Have | 8 |
| Redis Optimization | Should Have | 9 |
| Automated Testing | Must Have | 10 |
| Docker and Azure | Should Have | 11 |
| Documentation | Must Have | 12 |

---

## 7. Non-Functional Requirements

| Area | Requirement |
|---|---|
| Security | JWT, RBAC, input validation, HTTPS, no secrets in code |
| Performance | Efficient queries, caching, pagination |
| Scalability | Modular architecture, stateless API |
| Reliability | Global exception handling, retries for background jobs |
| Maintainability | SOLID principles and Clean Architecture |
| Logging | Serilog with structured logs and correlation ID |
| Testing | Unit and integration tests |
| Database | Referential integrity and transactions |
| Availability | Health checks and monitoring |
| Deployment | Docker and Azure |

---

## 8. Initial Database Entities

| Entity | Purpose |
|---|---|
| Users | Customer and admin accounts |
| Roles | User roles |
| UserRoles | User-to-role mapping |
| RefreshTokens | Refresh token lifecycle |
| Addresses | Shipping and billing addresses |
| Categories | Product categories (with parent for subcategories) |
| Products | Product information |
| ProductImages | Product images |
| Carts | Customer carts |
| CartItems | Products in a cart |
| Orders | Order header |
| OrderItems | Purchased products (snapshot of name, SKU, price) |
| Payments | Payment records |
| Inventory | Current stock |
| InventoryTransactions | Stock movement history |
| StockReservations | Reserved stock |
| Notifications | Notification history |
| AuditLogs | Important activity history |

**Common columns for most tables:** `Id`, `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `IsDeleted` (where soft delete is needed).

Detailed columns, constraints, and relationships will be finalized during database design for each phase.

---

## 9. API Endpoint Plan

All endpoints are under `/api`. Admin operations must have server-side authorization.

### Authentication

| Method | Endpoint | Access |
|---|---|---|
| POST | `/api/auth/register` | Public |
| POST | `/api/auth/login` | Public |
| POST | `/api/auth/refresh` | Public (valid refresh token) |
| POST | `/api/auth/logout` | Logged in |
| POST | `/api/auth/forgot-password` | Public |
| POST | `/api/auth/reset-password` | Public (valid reset token) |
| GET | `/api/users/me` | Logged in |
| PUT | `/api/users/me` | Logged in |

### Products and Categories

| Method | Endpoint | Access |
|---|---|---|
| GET | `/api/products` | Public |
| GET | `/api/products/{id}` | Public |
| POST | `/api/products` | Admin |
| PUT | `/api/products/{id}` | Admin |
| DELETE | `/api/products/{id}` | Admin |
| POST | `/api/products/{id}/images` | Admin |
| GET | `/api/categories` | Public |
| POST | `/api/categories` | Admin |
| PUT | `/api/categories/{id}` | Admin |

### Cart

| Method | Endpoint | Access |
|---|---|---|
| GET | `/api/cart` | Customer |
| POST | `/api/cart/items` | Customer |
| PUT | `/api/cart/items/{id}` | Customer |
| DELETE | `/api/cart/items/{id}` | Customer |

### Orders

| Method | Endpoint | Access |
|---|---|---|
| POST | `/api/orders` | Customer |
| GET | `/api/orders` | Customer (own) / Admin, Support (all) |
| GET | `/api/orders/{id}` | Owner / Admin / Support |
| POST | `/api/orders/{id}/cancel` | Owner / Admin |
| PUT | `/api/orders/{id}/status` | Admin / Support |

### Payments

| Method | Endpoint | Access |
|---|---|---|
| POST | `/api/payments/initiate` | Customer |
| POST | `/api/payments/webhook` | Gateway (signature checked) |
| POST | `/api/payments/{id}/refund` | Admin |

### Inventory and Admin

| Method | Endpoint | Access |
|---|---|---|
| GET | `/api/inventory` | Admin |
| POST | `/api/inventory/{productId}/adjust` | Admin |
| GET | `/api/admin/dashboard` | Admin |
| GET | `/api/admin/reports/{reportType}` | Admin |
| GET | `/api/health` | Public |

---

## 10. Development Timeline

| Week | Milestone |
|---|---|
| 1 | Architecture and setup (Phase 0) |
| 2 | Authentication (Phase 1) |
| 3 | Product and category management (Phase 2) |
| 4 | Shopping cart (Phase 3) |
| 5 | Checkout and orders (Phase 4) |
| 6 | Payment integration (Phase 5) |
| 7 | Inventory management (Phase 6) |
| 8 | Background jobs and notifications (Phase 7) |
| 9 | Admin dashboard (Phase 8) |
| 10 | Performance optimization (Phase 9) |
| 11 | Testing and bug fixing (Phase 10) |
| 12 | Docker, deployment and documentation (Phases 11–12) |

> The timeline is an estimate. Correct business logic and testing are more important than speed.

---

## 11. Development Approach

We follow a **phase-by-phase** process. For every phase:

1. Requirement analysis
2. Database design
3. Backend implementation
4. Frontend implementation
5. API integration
6. Testing and debugging
7. Documentation
8. Interview questions and technical explanations

**Rule:** We do not move to the next phase until the current phase is working and tested.

**Working style:** Claude writes the code one phase at a time in simple style. The developer runs, debugs and tests it before the next phase. GitHub, CI/CD and deployment are done by the developer with Claude's guidance.

---

## 12. Development Environment

**Required tools**

| Tool | Note |
|---|---|
| .NET 9 SDK | Required (note: .NET 9 support ended Nov 2026; can upgrade to .NET 10 later) |
| Node.js LTS and npm | Required |
| SQL Server (Developer or Express) | Required |
| SQL Server Management Studio | Required |
| Visual Studio 2022 (17.12+) or VS Code (C# Dev Kit) | Required for .NET 9 |
| Git and GitHub | Required |
| Docker Desktop | Required from Phase 11 (useful earlier for Redis) |
| Postman | API testing |

### First Milestone – Phase 0

- [x] Install the development tools.
- [ ] Create the GitHub repository.
- [x] Create the ASP.NET Core solution.
- [x] Set up Clean Architecture projects.
- [x] Create the React TypeScript app.
- [x] Configure SQL Server.
- [x] Make React talk to ASP.NET Core.

---

## 13. Project Completion Checklist

- [ ] Customer can register and log in.
- [ ] Admin can manage products and categories.
- [ ] Customer can search and browse products.
- [ ] Customer can add products to the cart.
- [ ] Customer can place and track orders.
- [ ] Payment works in sandbox mode.
- [ ] Inventory handles concurrent purchases correctly.
- [ ] Admin can manage orders and inventory.
- [ ] Email notifications work.
- [ ] Dashboard shows business reports.
- [ ] Redis caching is added and measured.
- [ ] Unit and integration tests pass.
- [ ] React frontend talks to .NET APIs.
- [ ] Docker setup works.
- [ ] Application is deployed.
- [ ] GitHub repository has proper documentation.

---

## 14. Out of Scope for Version 1

- Multi-vendor marketplace (sellers)
- Mobile apps
- Multiple currencies and languages
- Product reviews and ratings
- Coupon management UI (discount logic stays simple in v1)
- Real payment gateway in live mode

These can be added in a later version.

---

**Document status:** Initial PRD – ready for Phase 0 planning.
