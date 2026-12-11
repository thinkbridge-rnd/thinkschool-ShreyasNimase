# Seeds one collection with 50 quotes (the collection maximum) and prints its id.
# Usage: .\seed.ps1 [-BaseUrl http://localhost:5011]   (the API must be running in Development)
param([string]$BaseUrl = "http://localhost:5011", [int]$Count = 50)
$ErrorActionPreference = "Stop"

# Same credentials UserSeeder uses, read from user-secrets so nothing is hard-coded or printed.
$project = Join-Path $PSScriptRoot "..\..\..\quotes\quotes-api\QuotesApi"
$secrets = @{}
foreach ($line in (dotnet user-secrets list --project $project)) {
    if ($line -match '^(SeedUser:\w+) = (.*)$') { $secrets[$Matches[1]] = $Matches[2] }
}
$email = $secrets["SeedUser:Email"]
if (-not $email) { $email = Read-Host "Seed user email" }
$password = $secrets["SeedUser:Password"]
if (-not $password) {
    $password = [Net.NetworkCredential]::new("", (Read-Host "Seed user password" -AsSecureString)).Password
}

function Get-IdFromLocation($response) { [int](([string]$response.Headers.Location) -split '/')[-1] }

$login = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/auth/login" -ContentType "application/json" `
    -Body (@{ email = $email; password = $password } | ConvertTo-Json)
$headers = @{ Authorization = "Bearer $($login.access_token)" }

$collection = Invoke-WebRequest -UseBasicParsing -Method Post -Uri "$BaseUrl/api/collections" -Headers $headers `
    -ContentType "application/json" -Body (@{ name = "N+1 demo" } | ConvertTo-Json)
$collectionId = Get-IdFromLocation $collection

for ($i = 1; $i -le $Count; $i++) {
    $quote = Invoke-WebRequest -UseBasicParsing -Method Post -Uri "$BaseUrl/api/quotes" -Headers $headers `
        -ContentType "application/json" -Body (@{ author = "Seed"; text = "Quote $i for the N+1 demo" } | ConvertTo-Json)
    Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/collections/$collectionId/items" -Headers $headers `
        -ContentType "application/json" -Body (@{ quoteId = (Get-IdFromLocation $quote) } | ConvertTo-Json) | Out-Null
}

$collectionId
