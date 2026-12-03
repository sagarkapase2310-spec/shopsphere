"""
ShopSphere performance check (Phase 9).

Calls some API endpoints many times and prints:
  avg ms, p95 ms (95% of calls were faster than this), and response size in bytes.

Use a database with MANY rows (see tools/perf/README.md), otherwise every call is fast
and the numbers mean nothing.

Run:  python tools/perf/measure.py http://localhost:5099 "before"
"""
import json
import sys
import time
import urllib.request

BASE = sys.argv[1] if len(sys.argv) > 1 else "http://localhost:5099"
LABEL = sys.argv[2] if len(sys.argv) > 2 else "run"
RUNS = 30
WARMUP = 3

ADMIN_EMAIL = "admin@shopsphere.com"
ADMIN_PASSWORD = "Admin@123"


def call(path, token=None, compressed=False):
    """Calls one URL. Returns (milliseconds, size of the body in bytes, http status)."""
    request = urllib.request.Request(BASE + path)
    if token:
        request.add_header("Authorization", "Bearer " + token)
    if compressed:
        request.add_header("Accept-Encoding", "gzip, br")
    start = time.perf_counter()
    try:
        with urllib.request.urlopen(request, timeout=60) as response:
            body = response.read()
            status = response.status
    except urllib.error.HTTPError as error:
        body = error.read()
        status = error.code
    ms = (time.perf_counter() - start) * 1000
    return ms, len(body), status


def login():
    data = json.dumps({"email": ADMIN_EMAIL, "password": ADMIN_PASSWORD}).encode()
    request = urllib.request.Request(BASE + "/api/auth/login", data=data, headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(request) as response:
        return json.loads(response.read())["accessToken"]


def measure(name, path, token=None):
    for _ in range(WARMUP):
        call(path, token, compressed=True)

    times = []
    size_plain = call(path, token, compressed=False)[1]
    size_compressed = 0
    status = 0
    for _ in range(RUNS):
        ms, size_compressed, status = call(path, token, compressed=True)
        times.append(ms)

    times.sort()
    avg = sum(times) / len(times)
    p95 = times[int(len(times) * 0.95) - 1]
    print(f"{name:<42} avg {avg:7.1f} ms   p95 {p95:7.1f} ms   size {size_plain:>7} B -> sent {size_compressed:>7} B   (HTTP {status})")
    return {"name": name, "avg": round(avg, 1), "p95": round(p95, 1), "size": size_plain, "sent": size_compressed}


def main():
    token = login()
    print(f"=== {LABEL} ({RUNS} calls each, {BASE}) ===")
    results = [
        measure("Product list (home, page 1)", "/api/products?page=1&pageSize=12"),
        measure("Product search 'Phone' sorted by price", "/api/products?search=Phone&sortBy=price_asc&page=5&pageSize=12"),
        measure("Product list price filter", "/api/products?minPrice=1000&maxPrice=5000&sortBy=price_desc&page=3&pageSize=12"),
        measure("Product list 50 items (big response)", "/api/products?page=2&pageSize=50"),
        measure("Admin dashboard", "/api/admin/dashboard", token),
        measure("Sales report by month (1 year)", "/api/admin/reports/sales?groupBy=month&from=2025-12-01&to=2026-12-31", token),
        measure("Orders list, status Pending", "/api/orders/manage?status=Pending&page=3", token),
        measure("Product performance report (1 year)", "/api/admin/reports/products?from=2025-12-01&to=2026-12-31", token),
    ]
    with open(f"perf-{LABEL}.json", "w") as f:
        json.dump(results, f, indent=2)


if __name__ == "__main__":
    main()
