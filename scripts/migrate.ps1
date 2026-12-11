param(
    [string]$MigrationName = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$infra = "$root\backend\src\HamyarGhasst.Infrastructure\HamyarGhasst.Infrastructure.csproj"
$api = "$root\backend\src\HamyarGhasst.Api\HamyarGhasst.Api.csproj"

if (-not [string]::IsNullOrWhiteSpace($MigrationName)) {
    Write-Host "Adding EF Core migration '$MigrationName'..." -ForegroundColor Cyan
    dotnet ef migrations add $MigrationName --project $infra --startup-project $api --output-dir Persistence\Migrations
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Write-Host "Applying EF Core migrations to database..." -ForegroundColor Cyan
dotnet ef database update --project $infra --startup-project $api
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
