$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$frontendDir = "$root\frontend"

if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    Write-Error "Node.js / npm is not installed. Install Node.js LTS (e.g. winget install OpenJS.NodeJS.LTS) first."
    exit 1
}

if (-not (Test-Path "$frontendDir\.env.local") -and (Test-Path "$frontendDir\.env.example")) {
    Copy-Item "$frontendDir\.env.example" "$frontendDir\.env.local"
    Write-Host "Created frontend\.env.local from .env.example." -ForegroundColor Yellow
}

$feHost = "localhost"
$fePort = "3000"
if (Test-Path "$frontendDir\.env.local") {
    Get-Content "$frontendDir\.env.local" | ForEach-Object {
        if ($_ -match '^FRONTEND_HOST=(.+)$') { $feHost = $matches[1].Trim() }
        if ($_ -match '^FRONTEND_PORT=(\d+)$') { $fePort = $matches[1].Trim() }
    }
}

Push-Location $frontendDir
try {
    if (-not (Test-Path "node_modules")) {
        npm install
    }
    Write-Host "Starting Next.js frontend on http://${feHost}:${fePort} ..." -ForegroundColor Cyan
    npx next dev -H $feHost -p $fePort
}
finally {
    Pop-Location
}
