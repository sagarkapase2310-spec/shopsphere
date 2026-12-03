# How to run the tests

| Kind | Where | Needs SQL Server? | Command |
|---|---|---|---|
| Backend unit tests (47) | `tests/ShopSphere.UnitTests` | No (SQLite in memory) | `dotnet test tests/ShopSphere.UnitTests` |
| Backend integration tests (15) | `tests/ShopSphere.IntegrationTests` | Yes | `dotnet test tests/ShopSphere.IntegrationTests` |
| Frontend tests (24) | `shopsphere-ui/src/**/*.test.ts(x)` | No | `cd shopsphere-ui` then `npm test` |

Run all .NET tests: `dotnet test` (from the solution folder).

## Unit tests (fast, no server)
- `Validators/` – FluentValidation rules (invalid product data).
- `Domain/` – order status rules (who can cancel, which status changes are allowed).
- `Services/` – the real services (Product, Cart, Inventory, Order, Payment) on a fresh **SQLite in-memory** database per test.
  Email/notification and file storage are replaced with **Moq** mocks, so a test can check "was an email queued?".

## Integration tests (real SQL Server)
- `Api/` – starts the **real API in memory** with `WebApplicationFactory<Program>` and calls it over HTTP:
  login, 401/403, product create/validation, duplicate order (same Idempotency-Key at the same moment),
  cancel gives stock back, same webhook 3 times, wrong webhook signature.
  Database: `ShopSphereDb_ApiTests` (deleted and created again on every run).
- `InventoryConcurrencyTests` – the "10 in stock, two buyers of 7 at the same time" scenario.
  Database: `ShopSphereDb_Tests`.

**Connection string:** on your PC the tests read the API user-secret `ConnectionStrings:SQLServerConn`
and only change the database name. In CI, set the environment variable `SHOPSPHERE_TEST_DB`
with `{db}` where the database name goes, for example:

```
SHOPSPHERE_TEST_DB=Server=localhost,1433;Database={db};User Id=sa;Password=<pwd>;TrustServerCertificate=True
```

No connection string found = the integration tests are **skipped** (not failed).

## Frontend tests
Vitest + React Testing Library (+ jsdom as a fake browser):
helpers (`formatPrice`, `getErrorMessage`), components (`Pagination`, `StatusBadge`),
`ProtectedRoute` (not logged in → login, customer → access denied, admin → page) and the `LoginPage`
(error message, redirect by role). `npm run test:watch` runs them again on every save.
