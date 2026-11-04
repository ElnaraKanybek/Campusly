<#
.SYNOPSIS
    Drops the Campus Marketplace database and deletes uploaded images so the team can start clean.
    The database is recreated automatically (with seed data) the next time the API starts in Development.
.NOTES
    Stop the API first. Dropping the database while the API is using it will disconnect it.
#>
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

dotnet tool restore
dotnet build CampusMarketplace.sln -nologo -v q
if ($LASTEXITCODE -ne 0) {
    Write-Error 'Build failed; the database was not dropped.'
}

Write-Host 'Dropping CampusMarketplace...' -ForegroundColor Cyan
dotnet ef database drop --force --no-build --project src/CampusMarketplace.Data --startup-project src/CampusMarketplace.Api
if ($LASTEXITCODE -ne 0) {
    Write-Error 'Failed to drop the database.'
}

$uploads = Join-Path $repoRoot 'src/CampusMarketplace.Api/App_Data/uploads'
if (Test-Path $uploads) {
    Remove-Item $uploads -Recurse -Force
    Write-Host 'Deleted uploaded media files.'
}

Write-Host 'Database dropped. Start the API to recreate it.' -ForegroundColor Green
