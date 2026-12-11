$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

Write-Host "Starting HamyarGhasst API..." -ForegroundColor Cyan
dotnet run --project "$root\backend\src\HamyarGhasst.Api\HamyarGhasst.Api.csproj" --launch-profile http
