# Builds the signed Android APK into publish\release\LifeCraft-Android.apk.
# It asks for the signing password; the password is not saved and not shown.
# Usage:  powershell -ExecutionPolicy Bypass -File tools\Build-Android.ps1
param(
    [string]$KeyStore = (Join-Path $HOME 'LifeCraft-Signing\lifecraft-release.keystore'),
    [string]$JavaHome = 'C:\Program Files\Android\openjdk\jdk-21.0.8',
    [string]$AndroidSdk = (Join-Path $env:LOCALAPPDATA 'Android\Sdk')
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$work = Join-Path $root 'publish\android'
$release = Join-Path $root 'publish\release'

if (-not (Test-Path $KeyStore)) { throw "No signing key at $KeyStore. Create it first with tools\New-AndroidKey.ps1" }

$secure = Read-Host -AsSecureString 'Signing key password'
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
try {
    # Handed to the build through an environment variable, so it never appears on a command line.
    $env:LIFEOS_KEYPASS = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }

    $arguments = @(
        'publish', (Join-Path $root 'LifeOS.App\LifeOS.App.csproj'), '-f', 'net10.0-android', '-c', 'Release',
        '-o', $work, '-p:AndroidPackageFormats=apk', '-p:AndroidKeyStore=true',
        "-p:AndroidSigningKeyStore=$KeyStore", '-p:AndroidSigningKeyAlias=lifecraft',
        '-p:AndroidSigningStorePass=env:LIFEOS_KEYPASS', '-p:AndroidSigningKeyPass=env:LIFEOS_KEYPASS'
    )
    if (Test-Path $JavaHome) { $arguments += "-p:JavaSdkDirectory=$JavaHome" }
    if (Test-Path $AndroidSdk) { $arguments += "-p:AndroidSdkDirectory=$AndroidSdk" }

    & dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
}
finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    Remove-Item Env:\LIFEOS_KEYPASS -ErrorAction SilentlyContinue
}

$apk = Get-ChildItem $work -Filter '*-Signed.apk' | Select-Object -First 1
if (-not $apk) { throw "No signed APK was produced in $work" }
New-Item -ItemType Directory -Force $release | Out-Null
$target = Join-Path $release 'LifeCraft-Android.apk'
Copy-Item $apk.FullName $target -Force
Write-Host "APK ready: $target"
