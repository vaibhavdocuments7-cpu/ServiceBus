# ============================================================================
# setup-azure-servicebus.ps1
# ============================================================================
# PURPOSE:
#   Creates all required Azure Service Bus resources:
#   - Service Bus Namespace
#   - 3 Topics (account, hr, transaction)
#   - 3 Subscriptions (one per topic)
#   - SQL Filters on subscriptions (optional)
#
# PREREQUISITES:
#   1. Azure CLI installed (az --version)
#   2. Logged in (az login)
#   3. Subscription selected (az account set -s "your-sub")
#
# USAGE:
#   .\setup-azure-servicebus.ps1
#
# COST:
#   Basic tier = ~$0.05/million operations (very cheap for learning)
# ============================================================================

$resourceGroup = "rg-servicebus-demo"
$location = "eastus"
$namespace = "sb-demo-$(Get-Random -Maximum 9999)"  # Must be globally unique

Write-Host "═══════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "  Azure Service Bus Setup Script" -ForegroundColor Cyan
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Cyan

# 1. Create Resource Group
Write-Host "`n[1/6] Creating Resource Group: $resourceGroup" -ForegroundColor Yellow
az group create --name $resourceGroup --location $location --output none

# 2. Create Service Bus Namespace
Write-Host "[2/6] Creating Service Bus Namespace: $namespace" -ForegroundColor Yellow
Write-Host "       (This takes 1-2 minutes...)" -ForegroundColor Gray
az servicebus namespace create `
    --name $namespace `
    --resource-group $resourceGroup `
    --location $location `
    --sku Basic `
    --output none

# Note: Basic SKU does NOT support Topics (only Queues)
# For Topics, use Standard or Premium SKU
Write-Host "       ⚠️  Upgrading to Standard SKU (required for Topics)..." -ForegroundColor Gray
az servicebus namespace update `
    --name $namespace `
    --resource-group $resourceGroup `
    --sku Standard `
    --output none

# 3. Create Topics
Write-Host "[3/6] Creating Topics..." -ForegroundColor Yellow
$topicNames = @("account-topic", "hr-topic", "transaction-topic")

foreach ($topic in $topicNames) {
    az servicebus topic create `
        --name $topic `
        --namespace-name $namespace `
        --resource-group $resourceGroup `
        --default-message-time-to-live "P1D" `
        --max-size 1024 `
        --enable-duplicate-detection $true `
        --duplicate-detection-history-time-window "PT10M" `
        --output none
    Write-Host "       ✅ Created topic: $topic" -ForegroundColor Green
}

# 4. Create Subscriptions
Write-Host "[4/6] Creating Subscriptions..." -ForegroundColor Yellow
$subscriptions = @(
    @{ Topic = "account-topic"; Sub = "account-subscription" },
    @{ Topic = "hr-topic"; Sub = "hr-subscription" },
    @{ Topic = "transaction-topic"; Sub = "transaction-subscription" }
)

foreach ($sub in $subscriptions) {
    az servicebus topic subscription create `
        --name $sub.Sub `
        --topic-name $sub.Topic `
        --namespace-name $namespace `
        --resource-group $resourceGroup `
        --max-delivery-count 10 `
        --default-message-time-to-live "P1D" `
        --dead-lettering-on-message-expiration $true `
        --output none
    Write-Host "       ✅ Created subscription: $($sub.Topic) → $($sub.Sub)" -ForegroundColor Green
}

# 4b. Create Queues (Point-to-Point messaging)
Write-Host "[4b/7] Creating Queues..." -ForegroundColor Yellow
$queueNames = @("order-queue", "notification-queue")

foreach ($queue in $queueNames) {
    az servicebus queue create `
        --name $queue `
        --namespace-name $namespace `
        --resource-group $resourceGroup `
        --default-message-time-to-live "P1D" `
        --max-delivery-count 10 `
        --dead-lettering-on-message-expiration $true `
        --max-size 1024 `
        --output none
    Write-Host "       ✅ Created queue: $queue" -ForegroundColor Green
}

# 5. Get Connection String
Write-Host "[5/7] Retrieving Connection String..." -ForegroundColor Yellow
$connStr = az servicebus namespace authorization-rule keys list `
    --name RootManageSharedAccessKey `
    --namespace-name $namespace `
    --resource-group $resourceGroup `
    --query primaryConnectionString `
    --output tsv

# 6. Display Results
Write-Host "`n[6/6] Setup Complete!" -ForegroundColor Yellow
Write-Host ""
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Green
Write-Host "  SETUP COMPLETE - Copy these values:" -ForegroundColor Green
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Green
Write-Host ""
Write-Host "Namespace:         $namespace.servicebus.windows.net" -ForegroundColor White
Write-Host "Resource Group:    $resourceGroup" -ForegroundColor White
Write-Host ""
Write-Host "Connection String:" -ForegroundColor White
Write-Host "$connStr" -ForegroundColor Cyan
Write-Host ""
Write-Host "Topics:" -ForegroundColor White
Write-Host "  - account-topic     → account-subscription" -ForegroundColor White
Write-Host "  - hr-topic          → hr-subscription" -ForegroundColor White
Write-Host "  - transaction-topic → transaction-subscription" -ForegroundColor White
Write-Host ""
Write-Host "⚡ Paste the connection string in both appsettings.json files" -ForegroundColor Yellow
Write-Host ""

# Cleanup command (for when you're done learning)
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Red
Write-Host "  TO DELETE ALL RESOURCES (save money):" -ForegroundColor Red
Write-Host "  az group delete --name $resourceGroup --yes" -ForegroundColor Red
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Red
