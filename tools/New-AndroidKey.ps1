# Creates the Android signing key. Run it ONCE. keytool asks you to type a password; nobody else sees it.
# Keep the file and the password safe (for example in a password manager and on a USB drive):
# without them you can never publish an update that installs over the old app.
# Usage:  powershell -ExecutionPolicy Bypass -File tools\New-AndroidKey.ps1
param(
    [string]$KeyStore = (Join-Path $HOME 'LifeCraft-Signing\lifecraft-release.keystore'),
    [string]$JavaHome = 'C:\Program Files\Android\openjdk\jdk-21.0.8'
)
$ErrorActionPreference = 'Stop'

$keytool = Join-Path $JavaHome 'bin\keytool.exe'
if (-not (Test-Path $keytool)) { throw "keytool was not found. Pass -JavaHome with the folder of your Java (JDK). Looked at: $keytool" }
if (Test-Path $KeyStore) { throw "A key already exists at $KeyStore. It is not overwritten." }

New-Item -ItemType Directory -Force (Split-Path -Parent $KeyStore) | Out-Null
Write-Host 'Choose a long password (at least 12 characters). Typing shows nothing on screen; that is normal.'
& $keytool -genkeypair -keystore $KeyStore -storetype PKCS12 -alias lifecraft -keyalg RSA -keysize 4096 -validity 10000 -dname 'CN=Ahsan Amin Gorsi'
if ($LASTEXITCODE -ne 0) { throw 'The key was not created.' }
Write-Host "Key created: $KeyStore"
Write-Host 'Back it up now, together with the password.'
