# Performance check (Phase 9)

We measure on a **separate database with many rows** (`ShopSphereDb_Perf`),
because with only a few products every query is fast and the numbers mean nothing.
Your normal database `ShopSphereDb` is not touched.

## 1. Create the perf database (once)

```powershell
# same connection string as the API, but Database=ShopSphereDb_Perf
dotnet ef database update -p src/ShopSphere.Infrastructure -s src/ShopSphere.API --connection "Server=...;Database=ShopSphereDb_Perf;...;Command Timeout=600"
```

## 2. Start the API on the perf database (port 5099)

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ConnectionStrings__SQLServerConn = "Server=...;Database=ShopSphereDb_Perf;..."
$env:ASPNETCORE_URLS = "http://localhost:5099"
dotnet run --project src/ShopSphere.API --no-launch-profile
```

The API creates the roles, the admin users and the sample products.
Then register one customer `perf@test.com` (for example in Swagger) and load test data
with `seed-perf-data.sql` (20,000 products, 50,000 orders):

```powershell
sqlcmd -S <server> -U sa -P <password> -d ShopSphereDb_Perf -C -I -i tools/perf/seed-perf-data.sql
```

## 3. Measure

```powershell
python tools/perf/measure.py http://localhost:5099 before
# ... change the code, restart the API ...
python tools/perf/measure.py http://localhost:5099 after
```

Each endpoint is called 30 times (after 3 warm-up calls). The script prints the average,
the p95 (95% of calls were faster) and the response size before/after compression.

Tip: after creating new indexes on a big table, run `UPDATE STATISTICS <table>` before measuring.
