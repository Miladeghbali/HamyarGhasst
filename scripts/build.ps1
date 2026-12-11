param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

Write-Host "Restoring and building HamyarGhasst backend ($Configuration)..." -ForegroundColor Cyan
dotnet restore "$root\backend\HamyarGhasst.sln"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

dotnet build "$root\backend\HamyarGhasst.sln" -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (Get-Command npm -ErrorAction SilentlyContinue) {
    if (Test-Path "$root\frontend\package.json") {
        Write-Host "Building Next.js frontend..." -ForegroundColor Cyan
        Push-Location "$root\frontend"
        try {
            npm ci
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            npm run build
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        }
        finally {
            Pop-Location
        }
    }
}
else {
    Write-Warning "Node.js/npm is not installed on this machine. Frontend build skipped."
}
