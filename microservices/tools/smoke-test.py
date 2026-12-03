# ShopSphere microservices - end-to-end smoke test (runs against the GATEWAY, http://localhost:5000)
#
# Start everything first (run-all.ps1), then from the "microservices" folder:   python tools/smoke-test.py
# It creates new test customers and orders every time. Takes about 1 minute
# (it waits ~40 s to watch an email go through 3 retries into the dead letter queue).
# Note: the gateway allows 10 logins per minute, so wait 1 minute before running it again.
import threading
import json, time, uuid, urllib.request, urllib.error, http.cookiejar

GW = "http://localhost:5000"
RESULTS = []
jar = http.cookiejar.CookieJar()
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))


def call(method, path, body=None, token=None, headers=None):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(GW + path, data=data, method=method)
    req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", "Bearer " + token)
    for k, v in (headers or {}).items():
        req.add_header(k, v)
    try:
        with opener.open(req, timeout=20) as r:
            text = r.read().decode()
            return r.status, (json.loads(text) if text.startswith(("{", "[")) else text)
    except urllib.error.HTTPError as e:
        text = e.read().decode()
        return e.code, (json.loads(text) if text.startswith(("{", "[")) else text)


def login(email, pwd):
    s, r = call("POST", "/api/auth/login", {"email": email, "password": pwd})
    assert s == 200, (s, r)
    return r["accessToken"]


def wait_order(token, oid, field, not_value, seconds=15):
    for _ in range(seconds * 2):
        s, o = call("GET", f"/api/orders/{oid}", token=token)
        if o[field] != not_value:
            return o
        time.sleep(0.5)
    return o


def check(name, ok, extra=""):
    RESULTS.append(ok)
    print(("PASS " if ok else "FAIL ") + name + ("  " + str(extra) if extra else ""))


# ---------- 1. register (event -> welcome email) ----------
email = f"ms{uuid.uuid4().hex[:6]}@test.com"
s, r = call("POST", "/api/auth/register", {"firstName": "Micro", "lastName": "Tester", "email": email, "password": "Micro@1234"})
check("register via gateway", s == 200, s)
cust = r["accessToken"]

# refresh cookie through gateway
s, r = call("POST", "/api/auth/refresh")
check("refresh token cookie works through gateway", s == 200, s)
cust = r.get("accessToken", cust)

admin = login("admin@shopsphere.com", "Admin@123")

# ---------- 2. catalog ----------
s, r = call("GET", "/api/products?pageSize=50")
check("product list", s == 200 and r["totalCount"] > 0, r.get("totalCount") if s == 200 else r)
products = {p["sku"]: p for p in r["items"]}
shoes = products["SHO-RUN-001"]
s, inv = call("GET", "/api/inventory?search=SHO-RUN-001", token=admin)
stock_before = inv["items"][0]["stockQuantity"]

# ---------- 3. cart + address ----------
s, r = call("POST", "/api/cart/items", {"productId": shoes["id"], "quantity": 2}, token=cust)
check("add to cart (Order -> Catalog HTTP)", s == 200 and r["items"][0]["productName"] == "Running Shoes", r if s != 200 else "")
s, addr = call("POST", "/api/addresses", {"fullName": "Micro Tester", "phone": "9999999999", "line1": "1 Queue Street", "line2": None,
                                          "city": "Pune", "state": "MH", "postalCode": "411001", "isDefault": True}, token=cust)
check("add address", s in (200, 201), s)

# ---------- 4. place order (saga) ----------
key = str(uuid.uuid4())
s, order = call("POST", "/api/orders", {"shippingAddressId": addr["id"], "billingAddressId": None}, token=cust, headers={"Idempotency-Key": key})
check("place order", s == 200, order if s != 200 else order["orderNumber"])
print("     stockStatus right after placing:", order["stockStatus"])
oid = order["id"]
o = wait_order(cust, oid, "stockStatus", "Waiting")
check("saga: Catalog reserved stock", o["stockStatus"] == "Reserved", o["stockStatus"])
s, inv = call("GET", "/api/inventory?search=SHO-RUN-001", token=admin)
check("stock went down by 2", inv["items"][0]["stockQuantity"] == stock_before - 2, inv["items"][0]["stockQuantity"])

# same key again -> same order
s, again = call("POST", "/api/orders", {"shippingAddressId": addr["id"], "billingAddressId": None}, token=cust, headers={"Idempotency-Key": key})
check("idempotency: same key = same order", s == 200 and again["id"] == oid)

# ---------- 5. pay online ----------
s, pay = call("POST", "/api/payments/initiate", {"orderId": oid, "method": "Online"}, token=cust)
check("initiate online payment (Payment -> Order HTTP)", s == 200, pay)
s, r = call("POST", "/api/payments/test-gateway/complete", {"gatewayOrderId": pay["gatewayOrderId"], "success": True}, token=cust)
check("test gateway pay", s == 200, r)
o = wait_order(cust, oid, "status", "Pending")
check("saga: payment.succeeded -> order Confirmed", o["status"] == "Confirmed", o["status"])

# ---------- 6. staff ships + delivers ----------
for st in ["Processing", "Shipped", "Delivered"]:
    s, r = call("PUT", f"/api/orders/{oid}/status", {"status": st, "note": "test"}, token=admin)
    check(f"admin -> {st}", s == 200, r if s != 200 else "")

# ---------- 7. COD order then cancel -> stock comes back ----------
call("POST", "/api/cart/items", {"productId": shoes["id"], "quantity": 3}, token=cust)
s, order2 = call("POST", "/api/orders", {"shippingAddressId": addr["id"], "billingAddressId": None}, token=cust, headers={"Idempotency-Key": str(uuid.uuid4())})
oid2 = order2["id"]
wait_order(cust, oid2, "stockStatus", "Waiting")
s, inv = call("GET", "/api/inventory?search=SHO-RUN-001", token=admin)
mid = inv["items"][0]["stockQuantity"]
s, pay2 = call("POST", "/api/payments/initiate", {"orderId": oid2, "method": "CashOnDelivery"}, token=cust)
check("COD selected", s == 200, pay2)
o2 = wait_order(cust, oid2, "status", "Pending")
check("saga: payment.cod-selected -> Confirmed", o2["status"] == "Confirmed", o2["status"])
s, r = call("POST", f"/api/orders/{oid2}/cancel", {"reason": "changed my mind"}, token=cust)
check("customer cancels", s == 200 and r["status"] == "Cancelled", r if s != 200 else "")
time.sleep(4)
s, inv = call("GET", "/api/inventory?search=SHO-RUN-001", token=admin)
check("compensation: Catalog gave 3 back", inv["items"][0]["stockQuantity"] == mid + 3, (mid, inv["items"][0]["stockQuantity"]))

# ---------- 8. stock reservation FAILS (race: stock lowered after the cart check) ----------
iphone = products["MOB-APL-16"]
s, inv = call("GET", "/api/inventory?search=MOB-APL-16", token=admin)
ist = inv["items"][0]["stockQuantity"]
call("POST", "/api/cart/items", {"productId": iphone["id"], "quantity": 1}, token=cust)
# Admin sets the stock to 0 after the item is in the cart -> the cart check stops the order.
call("POST", f"/api/inventory/{iphone['id']}/adjust", {"quantityChange": -ist, "reason": "test: empty"}, token=admin)
s, r = call("POST", "/api/orders", {"shippingAddressId": addr["id"], "billingAddressId": None}, token=cust, headers={"Idempotency-Key": str(uuid.uuid4())})
check("cart check blocks order when stock is 0 (sync check still exists)", s == 400, r)
call("POST", f"/api/inventory/{iphone['id']}/adjust", {"quantityChange": ist, "reason": "test: restore"}, token=admin)
call("DELETE", "/api/cart", token=cust)

# ---------- 9. dashboard (Order -> Identity + Catalog HTTP) ----------
s, d = call("GET", "/api/admin/dashboard", token=admin)
check("dashboard (API composition)", s == 200 and d["totalCustomers"] >= 1, (s, d.get("totalCustomers") if s == 200 else d))
s, rep = call("GET", "/api/admin/reports/inventory", token=admin)
check("inventory report comes from Catalog", s == 200 and rep["title"] == "Inventory (today)", s)

# ---------- 10. internal API NOT reachable through gateway ----------
s, r = call("GET", f"/api/internal/orders/{oid}")
check("internal API blocked at gateway", s == 404, s)

time.sleep(3)
s, n = call("GET", "/api/admin/notifications?page=1", token=admin)
types = [x["type"] + ":" + x["toEmail"] for x in n["items"] if x["toEmail"] == email]
print("     emails for this customer:", types)
check("emails: Welcome, OrderPlaced, OrderConfirmed, OrderShipped, OrderDelivered, OrderCancelled",
      all(any(t.startswith(k) for t in types) for k in ["Welcome", "OrderPlaced", "OrderConfirmed", "OrderShipped", "OrderDelivered", "OrderCancelled"]))

s, pays = call("GET", f"/api/payments/order/{oid}", token=cust)
check("payments of my order", s == 200 and pays[0]["status"] == "Succeeded", pays)

# =============== PART 2: saga failure, COD, webhook, retries, rate limit ===============


def new_customer(prefix="race"):
    email = f"{prefix}{uuid.uuid4().hex[:6]}@test.com"
    s, r = call("POST", "/api/auth/register", {"firstName": "Race", "lastName": "Buyer", "email": email, "password": "Race@1234"})
    tok = r["accessToken"]
    s, a = call("POST", "/api/addresses", {"fullName": "Race Buyer", "phone": "9999999999", "line1": "2 Saga Road", "line2": None,
                                           "city": "Pune", "state": "MH", "postalCode": "411001", "isDefault": True}, token=tok)
    return email, tok, a["id"]


# ---------- A. two buyers, 5 in stock, each wants 4 -> one must FAIL in the saga ----------
s, r = call("GET", "/api/products?pageSize=50")
mac = [p for p in r["items"] if p["sku"] == "LAP-APL-M3"][0]
s, inv = call("GET", "/api/inventory?search=LAP-APL-M3", token=admin)
st = inv["items"][0]["stockQuantity"]
call("POST", f"/api/inventory/{mac['id']}/adjust", {"quantityChange": 5 - st, "reason": "test: set to 5"}, token=admin) if st != 5 else None

buyers = [new_customer(), new_customer()]
for _, tok, _ in buyers:
    s, r = call("POST", "/api/cart/items", {"productId": mac["id"], "quantity": 4}, token=tok)
    assert s == 200, r

results = [None, None]


def place(i):
    _, tok, aid = buyers[i]
    results[i] = call("POST", "/api/orders", {"shippingAddressId": aid, "billingAddressId": None}, token=tok, headers={"Idempotency-Key": str(uuid.uuid4())})


threads = [threading.Thread(target=place, args=(i,)) for i in range(2)]
[t.start() for t in threads]; [t.join() for t in threads]
check("both orders accepted at first (cart check passed for both)", all(r[0] == 200 for r in results), [r[0] for r in results])

final = []
for i in range(2):
    o = wait_order(buyers[i][1], results[i][1]["id"], "stockStatus", "Waiting")
    final.append((o["stockStatus"], o["status"], o["history"][-1]["note"]))
print("     results:", final)
check("saga: exactly one Reserved, one Failed+Cancelled",
      sorted(f[0] for f in final) == ["Failed", "Reserved"] and any(f[1] == "Cancelled" for f in final))
s, inv = call("GET", "/api/inventory?search=LAP-APL-M3", token=admin)
check("stock = 1 (never below zero)", inv["items"][0]["stockQuantity"] == 1, inv["items"][0]["stockQuantity"])

# ---------- B. COD + Delivered -> Payment marks cash collected ----------
email, tok, aid = new_customer("cod")
s, r = call("GET", "/api/products?pageSize=50")
tee = [p for p in r["items"] if p["sku"] == "FAS-TSH-001"][0]
call("POST", "/api/cart/items", {"productId": tee["id"], "quantity": 1}, token=tok)
s, o = call("POST", "/api/orders", {"shippingAddressId": aid, "billingAddressId": None}, token=tok, headers={"Idempotency-Key": str(uuid.uuid4())})
wait_order(tok, o["id"], "stockStatus", "Waiting")
call("POST", "/api/payments/initiate", {"orderId": o["id"], "method": "CashOnDelivery"}, token=tok)
wait_order(tok, o["id"], "status", "Pending")
for stt in ["Processing", "Shipped", "Delivered"]:
    call("PUT", f"/api/orders/{o['id']}/status", {"status": stt, "note": "t"}, token=admin)
time.sleep(4)
s, pays = call("GET", f"/api/payments/order/{o['id']}", token=tok)
check("Delivered event -> COD payment Succeeded", pays[0]["status"] == "Succeeded", pays[0]["status"])

# ---------- C. duplicate webhook ----------
s, r = call("POST", "/api/payments/webhook", {"eventId": "x"}, headers={"X-Signature": "bad"})
check("webhook with wrong signature rejected", s == 401, s)

# ---------- D. email to fail@ -> retries -> dead letter ----------
femail = f"fail{uuid.uuid4().hex[:6]}@test.com"
call("POST", "/api/auth/register", {"firstName": "Fail", "lastName": "Mail", "email": femail, "password": "Fail@1234"})
print("     waiting ~40 s for 3 retries (10 s each)...")
time.sleep(42)
s, n = call("GET", "/api/admin/notifications?status=Failed", token=admin)
row = [x for x in n["items"] if x["toEmail"] == femail]
check("failed email row: 4 attempts", row and row[0]["attempts"] == 4, row[0]["attempts"] if row else None)
q = json.loads(urllib.request.urlopen(urllib.request.Request("http://localhost:15672/api/queues/%2F/notification-service.dead",
                                                              headers={"Authorization": "Basic Z3Vlc3Q6Z3Vlc3Q="})).read())
check("message is in notification-service.dead", q["messages"] >= 1, q["messages"])

# ---------- E. rate limit on login (10 per minute) ----------
codes = [call("POST", "/api/auth/login", {"email": "nobody@test.com", "password": "x"})[0] for _ in range(12)]
check("rate limit: 429 after 10 tries", 429 in codes, codes)

print()
print(f"{sum(RESULTS)} of {len(RESULTS)} checks passed")
