$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$apiDir = "$root\backend\src\HamyarGhasst.Api"
$localConfig = "$apiDir\appsettings.Local.json"
$devConfig = "$apiDir\appsettings.Development.json"
$exampleConfig = "$apiDir\appsettings.Development.example.json"

if (Test-Path $localConfig) {
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    Write-Host "Starting HamyarGhasst API using appsettings.Local.json ..." -ForegroundColor Cyan
    dotnet run --project "$apiDir\HamyarGhasst.Api.csproj" --no-launch-profile
}
else {
    if (-not (Test-Path $devConfig) -and (Test-Path $exampleConfig)) {
        Copy-Item $exampleConfig $devConfig
        Write-Host "Created appsettings.Development.json from example template." -ForegroundColor Yellow
    }
    Write-Host "Starting HamyarGhasst API on http://localhost:5145 ..." -ForegroundColor Cyan
    dotnet run --project "$apiDir\HamyarGhasst.Api.csproj" --launch-profile http
}
