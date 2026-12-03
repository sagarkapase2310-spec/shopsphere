# Stops the 5 services and the gateway (NOT the old monolith ShopSphere.API, NOT RabbitMQ).
# Usage:  .\stop-all.ps1
# To stop RabbitMQ too:  docker compose down

$names = @(
    "ShopSphere.Identity.API",
    "ShopSphere.Catalog.API",
    "ShopSphere.Order.API",
    "ShopSphere.Payment.API",
    "ShopSphere.Notification.API",
    "ShopSphere.Gateway"
)

foreach ($name in $names) {
    $process = Get-Process -Name $name -ErrorAction SilentlyContinue
    if ($process) {
        $process | Stop-Process -Force
        Write-Host "Stopped $name" -ForegroundColor Green
    }
}
