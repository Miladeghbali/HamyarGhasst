$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

Write-Host "Running HamyarGhasst backend tests..." -ForegroundColor Cyan
dotnet test "$root\backend\HamyarGhasst.sln" --configuration Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
