<#
.SYNOPSIS
    Ejecuta las pruebas, publica ManageSecrets.exe (un solo archivo, autocontenido)
    y genera el instalador con Inno Setup.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\build\crear-instalador.ps1

.EXAMPLE
    # Solo el ejecutable portable, sin instalador:
    powershell -ExecutionPolicy Bypass -File .\build\crear-instalador.ps1 -SoloExe

.NOTES
    Requisitos: SDK de .NET 10 (viene con Visual Studio 2026) e Inno Setup:
        winget install JRSoftware.InnoSetup
#>
[CmdletBinding()]
param(
    [switch]$SinPruebas,
    [switch]$SoloExe
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

# La versión sale de Directory.Build.props (<Version>), para que exe e instalador coincidan.
$props = [xml](Get-Content (Join-Path $root 'Directory.Build.props'))
$version = $props.Project.PropertyGroup |
    ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { $version = '0.1.0' }
Write-Host "ManageSecrets $version" -ForegroundColor Cyan

# 1) Pruebas -----------------------------------------------------------------
if (-not $SinPruebas) {
    Write-Host "`n[1/3] Ejecutando pruebas..." -ForegroundColor Cyan
    dotnet test (Join-Path $root 'ManageSecrets.sln') -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Las pruebas fallaron; no se genera el instalador.' }
}

# 2) Ejecutable ----------------------------------------------------------------
Write-Host "`n[2/3] Publicando ManageSecrets.exe..." -ForegroundColor Cyan
$publishDir = Join-Path $root 'artifacts\publish\win-x64'
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

dotnet publish (Join-Path $root 'src\ManageSecrets.App\ManageSecrets.App.csproj') `
    -c Release -r win-x64 --self-contained true -p:PublishProfile=Win-x64 --nologo
if ($LASTEXITCODE -ne 0) { throw 'Falló la publicación del ejecutable.' }

$exe = Join-Path $publishDir 'ManageSecrets.exe'
if (-not (Test-Path $exe)) { throw "No se generó $exe" }
$sizeMb = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host "Ejecutable portable: $exe ($sizeMb MB)" -ForegroundColor Green

if ($SoloExe) { return }

# 3) Instalador -----------------------------------------------------------------
Write-Host "`n[3/3] Generando instalador con Inno Setup..." -ForegroundColor Cyan
$candidates = @(
    (Get-Command 'iscc.exe' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source),
    "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "$env:USERPROFILE\scoop\apps\inno-setup\current\ISCC.exe"
)
$iscc = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) {
    throw "No se encontró Inno Setup. Instálalo con:  winget install JRSoftware.InnoSetup  y vuelve a ejecutar este script."
}

& $iscc "/DMyAppVersion=$version" (Join-Path $root 'installer\ManageSecrets.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup no pudo compilar el instalador.' }

$setup = Get-ChildItem (Join-Path $root 'artifacts\installer') -Filter '*.exe' |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
Write-Host "`nListo. Instalador: $($setup.FullName)" -ForegroundColor Green
