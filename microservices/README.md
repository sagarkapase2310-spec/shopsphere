# ShopSphere – Microservices version

The same shop as the monolith (`../src`), split into **5 small services + 1 gateway**.
They talk to each other in two ways: **HTTP** (when they need an answer now) and **RabbitMQ events** (when something happened).

The monolith is still in `../src` and still works. It is kept so you can compare the two.

---

## 1. The big picture

```
                         React app (http://localhost:5173)
                                      │
                                      ▼
                     ┌──────── API Gateway :5000 ────────┐   CORS, rate limiting, compression
                     │   (YARP: looks at the URL and     │   one address for the browser
                     │    forwards to the right service) │
                     └──┬───────┬───────┬───────┬───────┬┘
                        ▼       ▼       ▼       ▼       ▼
                   Identity Catalog  Order  Payment Notification
                     :5101   :5102   :5103   :5104    :5105
                       │       │       │       │        │
                     own DB  own DB  own DB  own DB   own DB        (5 SQL Server databases)
                       │       │       │       │        │
                       └───────┴───────┴───┬───┴────────┘
                                           ▼
                                RabbitMQ (exchange "shopsphere.events")
```

| Service | Port | Owns (its own database) | Publishes events | Listens to |
|---|---|---|---|---|
| **Identity** | 5101 | users, roles, login, JWT, refresh tokens — `ShopSphere_IdentityDb` | `identity.user-registered`, `identity.password-reset-requested` | – |
| **Catalog** | 5102 | categories, products, images, stock, stock history — `ShopSphere_CatalogDb` | `catalog.stock-reserved`, `catalog.stock-reservation-failed`, `catalog.low-stock` | `order.placed`, `order.status-changed` |
| **Order** | 5103 | carts, addresses, orders, reports — `ShopSphere_OrderDb` | `order.placed`, `order.status-changed`, `order.cart-abandoned` | `catalog.stock-*`, `payment.*` |
| **Payment** | 5104 | payments, webhooks, refunds — `ShopSphere_PaymentDb` | `payment.cod-selected`, `payment.succeeded`, `payment.failed`, `payment.refunded` | `order.status-changed` |
| **Notification** | 5105 | emails — `ShopSphere_NotificationDb` | – | `identity.*`, `order.status-changed`, `order.cart-abandoned`, `catalog.low-stock` |
| **Gateway** | 5000 | nothing (no database) | – | – |

**Rule number 1 of microservices:** a service NEVER reads another service's database.
If it needs data, it (a) reads it from the JWT, (b) keeps a copy from an event, or (c) asks the other service over HTTP.

---

## 2. Folders

```
microservices/
├── ShopSphere.Microservices.sln
├── run-all.ps1 / stop-all.ps1       start / stop everything
├── docker-compose.yml               RabbitMQ
├── BuildingBlocks/
│   ├── ShopSphere.Contracts/        the "shared language": event classes + routing keys + internal API models
│   └── ShopSphere.BuildingBlocks/   shared code: JWT check, RabbitMQ connection, outbox, consumer base class
├── Gateway/ShopSphere.Gateway/      YARP reverse proxy (routes are in appsettings.json)
├── Services/
│   ├── Identity/ShopSphere.Identity.API/
│   ├── Catalog/ShopSphere.Catalog.API/
│   ├── Order/ShopSphere.Order.API/
│   ├── Payment/ShopSphere.Payment.API/
│   └── Notification/ShopSphere.Notification.API/
└── tools/
    ├── copy-monolith-data.sql       one-time copy of the monolith data into the 5 databases
    └── smoke-test.py                end-to-end test through the gateway (33 checks)
```

Every service has the same simple folders: `Controllers`, `Services`, `Entities`, `DTOs`, `Data` (DbContext + migrations), `Consumers` (RabbitMQ listeners).
Most code was **copied from the monolith** and only the parts that crossed a service border were changed.

---

## 3. How to run

**Needs:** Docker Desktop running, SQL Server, .NET 9.

```powershell
cd D:\Projects\ShopSphere\microservices
.\run-all.ps1          # starts RabbitMQ + 6 windows (one per service)
```

Then the React app (it already points to the gateway, see `shopsphere-ui/.env`):

```powershell
cd D:\Projects\ShopSphere\shopsphere-ui
npm run dev            # http://localhost:5173
```

| What | Where |
|---|---|
| Shop (React) | http://localhost:5173 |
| Gateway health (all services) | http://localhost:5000/api/health |
| RabbitMQ dashboard | http://localhost:15672 (guest / guest) |
| Swagger of one service | http://localhost:5101/swagger … http://localhost:5105/swagger |

Stop: `.\stop-all.ps1` (does NOT stop the old monolith). Stop RabbitMQ: `docker compose down`.

**Logins:** the same as the monolith (`CREDENTIALS.local.md`) — the data was copied with `tools/copy-monolith-data.sql`.

**Secrets:** all services share ONE user-secrets store (`UserSecretsId = shopsphere-microservices`):
`ConnectionStrings:IdentityDb / CatalogDb / OrderDb / PaymentDb / NotificationDb`, `JwtSettings:SecretKey`,
`SeedSettings:*Password`, `PaymentSettings:WebhookSecret`. See them with
`dotnet user-secrets list --project Services/Identity/ShopSphere.Identity.API`.

**Databases** are created automatically when a service starts (`Database.MigrateAsync()` in Program.cs).

---

## 4. How RabbitMQ is used

### Exchange, routing keys, queues
- ONE exchange: **`shopsphere.events`**, type **topic**, durable.
- Every event has a **routing key** = its name, for example `order.placed` (all names: `Contracts/RoutingKeys.cs`).
- Every service that listens has its **own queue** and **binds** it to the keys it wants.
  Example: queue `catalog-service` is bound to `order.placed` and `order.status-changed`.
- One event can go to **many** queues: `order.status-changed` goes to Catalog, Payment AND Notification.

### Retry + dead letter queue (replaces Hangfire retries)
For each listening service, `RabbitMqConsumer` (BuildingBlocks) creates 3 queues:

| Queue | Job |
|---|---|
| `notification-service` | normal queue |
| `notification-service.retry` | a failed message waits here **10 seconds** (message TTL), then RabbitMQ moves it back to the normal queue by itself (dead-letter settings) |
| `notification-service.dead` | after **3 retries** the message stays here. Look at it in the dashboard (Queues → Get messages), fix the problem, then move it back |

Try it: register a user whose email starts with `fail` (for example `fail2@test.com`). The fake email sender always fails for these,
so you can watch the message go to `.retry` three times and then to `.dead`.

### Manual ack
Consumers use `autoAck: false`. We say "done" (`BasicAckAsync`) only AFTER the work is saved.
If the service crashes in the middle, RabbitMQ gives the message again.

---

## 5. The 3 patterns that make it reliable

| Pattern | Problem it solves | Where |
|---|---|---|
| **Outbox** | "Order saved but the event was never sent" (or the opposite). The event is saved as a row in the service's OWN database, in the SAME transaction as the data. A background worker (`OutboxPublisher`) sends the rows to RabbitMQ every 2 seconds, with **publisher confirms**. | `BuildingBlocks/Messaging/OutboxMessage.cs`, `OutboxPublisher.cs`, table `OutboxMessages` |
| **Inbox (idempotent consumer)** | RabbitMQ is "at least once": the same message can arrive twice. Every handled `MessageId` is saved; a second copy is skipped. | table `ProcessedMessages` (Notification uses the unique `EventId` column instead) |
| **Saga** | One business process across services, without one big transaction. | see below |

---

## 6. The order saga (step by step)

```
Customer      Order service              Catalog service            Payment service       Notification
   │ Place order   │                          │                          │                     │
   │──────────────►│ save order (Pending,     │                          │                     │
   │               │ StockStatus=Waiting)     │                          │                     │
   │               │ + outbox order.placed ──►│ reserve ALL items        │                     │
   │               │                          │ (or none)                │                     │
   │               │◄── catalog.stock-reserved│                          │                     │
   │               │ StockStatus=Reserved     │                          │                     │
   │               │ order.status-changed ───────────────────────────────────────────────────►│ "We received your order"
   │ Pay online    │                          │                          │                     │
   │─────────────────────────────────────────────────────────────────────►│ webhook OK          │
   │               │◄───────────────────────────────────── payment.succeeded                    │
   │               │ Confirmed                │                          │                     │
   │               │ order.status-changed ───────────────────────────────────────────────────►│ "Your order is confirmed"
```

**When something goes wrong (compensation = the "undo" step):**
- Not enough stock → Catalog publishes `catalog.stock-reservation-failed` → Order cancels the order (nothing to undo).
- Customer cancels / payment time is over (30 min, `ReservationExpiryWorker`) → Order publishes `order.status-changed` (Cancelled)
  → Catalog **gives the stock back**.
- Payment arrives for an order that is already cancelled → Order writes "needs refund" in the history.

Because of this, the UI shows **"Checking stock…"** for about a second after placing an order, and
**"Confirming your order…"** after paying. This is called **eventual consistency**: the data becomes correct a moment later.

---

## 7. HTTP between services (synchronous)

| Caller → Service | URL | Why |
|---|---|---|
| Order → Catalog | `POST /api/internal/products/lookup` | cart prices, order snapshot (name, SKU, price) |
| Order → Catalog | `GET /api/internal/low-stock`, `GET /api/internal/reports/inventory` | admin dashboard / reports |
| Order → Identity | `GET /api/internal/customer-count` | admin dashboard |
| Payment → Order | `GET /api/internal/orders/{id}` | owner, status, stock status and total before a payment |

The gateway has **no route** for `/api/internal/...`, so the browser can never call them.
(In a real company you would also protect them with a network rule or a service token.)

The dashboard is built from 3 services — this is called **API composition**.

---

## 8. What moved where (monolith → microservices)

| Monolith | Microservices |
|---|---|
| One database `ShopSphereDb` | 5 databases; foreign keys between them removed (only ids are kept) |
| One transaction for order + stock + cart | Saga (events + compensation) |
| `INotificationService` called directly | Events → Notification service |
| Hangfire jobs + retries + dashboard | `BackgroundService` workers (Order) + RabbitMQ retry/dead queues + RabbitMQ dashboard |
| Rate limiting, CORS, compression in the API | In the gateway |
| `[EnableRateLimiting("auth")]` | Gateway route `auth-limited` with `"RateLimiterPolicy": "auth"` |
| User name/email read from the Users table | Read from the JWT (`User.GetEmail()`, `User.GetFullName()`) |

---

## 9. Not done (good next steps)

- **Docker images for each service** + one `docker-compose.yml` for everything (Phase 11 — your part).
- **Distributed tracing** (OpenTelemetry + Jaeger/Seq) to follow one request across services.
- **Resilience** for HTTP calls (Polly: retry + circuit breaker) — `Microsoft.Extensions.Http.Resilience`.
- **RS256 JWT** (private key only in Identity) instead of one shared secret.
- **Unit/integration tests per service** (the monolith tests in `../tests` still test the monolith).
- **Health checks** with `AspNetCore.HealthChecks.*` and a Kubernetes-style readiness probe.
