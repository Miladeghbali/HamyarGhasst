$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    Write-Error "Node.js / npm is not installed. Install Node.js LTS (e.g. winget install OpenJS.NodeJS.LTS) first."
    exit 1
}

Push-Location "$root\frontend"
try {
    if (-not (Test-Path "node_modules")) {
        npm install
    }
    npm run dev
}
finally {
    Pop-Location
}
