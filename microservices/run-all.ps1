# Starts RabbitMQ (Docker) + the 5 services + the gateway.
# Each service opens in its OWN PowerShell window, so you can watch its log.
# Usage (from the "microservices" folder):   .\run-all.ps1

$root = $PSScriptRoot

# 1. RabbitMQ (docker compose starts it only if it is not running yet)
Write-Host "Starting RabbitMQ..." -ForegroundColor Cyan
docker compose -f "$root\docker-compose.yml" up -d

# 2. Build once (so the 6 windows do not all build at the same time)
Write-Host "Building..." -ForegroundColor Cyan
dotnet build "$root\ShopSphere.Microservices.sln" --nologo -v q
if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed. Fix the errors first." -ForegroundColor Red
    exit 1
}

# 3. Start the services (name, folder)
$services = @(
    @("Identity     :5101", "Services\Identity\ShopSphere.Identity.API"),
    @("Catalog      :5102", "Services\Catalog\ShopSphere.Catalog.API"),
    @("Order        :5103", "Services\Order\ShopSphere.Order.API"),
    @("Payment      :5104", "Services\Payment\ShopSphere.Payment.API"),
    @("Notification :5105", "Services\Notification\ShopSphere.Notification.API"),
    @("Gateway      :5000", "Gateway\ShopSphere.Gateway")
)

foreach ($service in $services) {
    $title = $service[0]
    $folder = Join-Path $root $service[1]
    Write-Host "Starting $title" -ForegroundColor Green
    Start-Process powershell -ArgumentList "-NoExit", "-Command", "`$host.UI.RawUI.WindowTitle = '$title'; Set-Location '$folder'; dotnet run --no-build"
}

Write-Host ""
Write-Host "React app should call:  http://localhost:5000  (the gateway)" -ForegroundColor Yellow
Write-Host "Health of all services: http://localhost:5000/api/health" -ForegroundColor Yellow
Write-Host "RabbitMQ dashboard:     http://localhost:15672  (guest / guest)" -ForegroundColor Yellow
