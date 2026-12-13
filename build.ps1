# build.ps1
# Compila el plugin y genera QuickLook.Plugin.RevitInfo.qlplugin
#
# Uso (desde la carpeta del proyecto):
#   .\build.ps1
#   .\build.ps1 -QuickLookDir "D:\Programas\QuickLook"   (si no encuentra QuickLook solo)

param([string]$QuickLookDir)

$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$nombre = 'QuickLook.Plugin.RevitInfo'

# 1) Verificar el SDK de .NET
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Host "No se encontro 'dotnet'. Instala el .NET 8 SDK:" -ForegroundColor Red
    Write-Host "  winget install Microsoft.DotNet.SDK.8"
    exit 1
}

# 2) Ubicar QuickLook.Common.dll en la instalacion de QuickLook
$candidatos = @()
if ($QuickLookDir) { $candidatos += $QuickLookDir }
$proc = Get-Process QuickLook -ErrorAction SilentlyContinue | Select-Object -First 1
if ($proc -and $proc.Path) { $candidatos += (Split-Path $proc.Path) }
$candidatos += @(
    (Join-Path $env:LOCALAPPDATA 'Programs\QuickLook'),
    (Join-Path $env:ProgramFiles 'QuickLook'),
    (Join-Path ${env:ProgramFiles(x86)} 'QuickLook')
)

$dllComun = $null
foreach ($c in $candidatos) {
    $p = Join-Path $c 'QuickLook.Common.dll'
    if (Test-Path -LiteralPath $p) { $dllComun = $p; break }
}
if (-not $dllComun) {
    Write-Host "No se encontro QuickLook.Common.dll. Rutas revisadas:" -ForegroundColor Red
    $candidatos | ForEach-Object { Write-Host "  $_" }
    Write-Host "Abre QuickLook y vuelve a ejecutar, o indica la carpeta con -QuickLookDir" -ForegroundColor Yellow
    exit 1
}
New-Item -ItemType Directory -Force -Path 'lib' | Out-Null
Copy-Item -LiteralPath $dllComun -Destination 'lib\QuickLook.Common.dll' -Force
Write-Host "QuickLook.Common.dll tomada de: $dllComun" -ForegroundColor Cyan

# 3) Compilar
dotnet build -c Release
if ($LASTEXITCODE -ne 0) { Write-Host "La compilacion fallo." -ForegroundColor Red; exit 1 }

# 4) Empaquetar: un .qlplugin es un .zip con la dll + el archivo de metadatos
$dll = Join-Path 'bin\Release' "$nombre.dll"
$tmp = Join-Path $env:TEMP "$nombre-pack"
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
New-Item -ItemType Directory -Path $tmp | Out-Null
Copy-Item $dll, 'QuickLook.Plugin.Metadata.config' -Destination $tmp

$zip = Join-Path $PSScriptRoot "$nombre.zip"
$out = Join-Path $PSScriptRoot "$nombre.qlplugin"
if (Test-Path $zip) { Remove-Item $zip -Force }
if (Test-Path $out) { Remove-Item $out -Force }
Compress-Archive -Path (Join-Path $tmp '*') -DestinationPath $zip
Rename-Item $zip "$nombre.qlplugin"
Remove-Item $tmp -Recurse -Force

Write-Host ""
Write-Host "Listo: $out" -ForegroundColor Green
Write-Host "Para instalar: selecciona el .qlplugin en el Explorador, presiona Espacio y haz clic en Install."
