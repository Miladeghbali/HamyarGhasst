param(
    [string]$MigrationName = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$backendDir = "$root\backend"
$infra = "src\HamyarGhasst.Infrastructure\HamyarGhasst.Infrastructure.csproj"

Push-Location $backendDir
try {
    dotnet tool restore | Out-Null

    if (-not [string]::IsNullOrWhiteSpace($MigrationName)) {
        Write-Host "Adding EF Core migration '$MigrationName'..." -ForegroundColor Cyan
        dotnet tool run dotnet-ef migrations add $MigrationName --project $infra --startup-project $infra --output-dir Persistence\Migrations
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }

    Write-Host "Applying EF Core migrations to database..." -ForegroundColor Cyan
    dotnet tool run dotnet-ef database update --project $infra --startup-project $infra
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally {
    Pop-Location
}
