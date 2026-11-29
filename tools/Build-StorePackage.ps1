# Builds the Microsoft Store package (.msix) into publish\store.
# Usage (from the repository folder):  powershell -ExecutionPolicy Bypass -File tools\Build-StorePackage.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'publish\store'

[xml]$manifest = Get-Content (Join-Path $root 'LifeOS.App\Platforms\Windows\Package.appxmanifest') -Raw
if ($manifest.Package.Identity.Publisher -match '00000000-0000') {
    Write-Warning 'Package.appxmanifest still has the placeholder publisher. Fine for a test, but the Store will refuse it.'
}

dotnet publish (Join-Path $root 'LifeOS.App\LifeOS.App.csproj') -f net10.0-windows10.0.19041.0 -c Release `
    -r win-x64 -p:Store=true "-p:AppxPackageDir=$out\"
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }

$package = Get-ChildItem $out -Recurse -Filter *.msix | Where-Object { $_.FullName -notmatch '\\Dependencies\\' } |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $package) { throw "No .msix file was produced in $out" }
Write-Host "Store package: $($package.FullName)"
