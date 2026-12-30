$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }

$publishDir = Join-Path $root "dist\TaskleistenStarter"
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null

& $dotnet publish (Join-Path $root "src\TaskleistenStarter\TaskleistenStarter.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "Publish der Anwendung ist fehlgeschlagen." }

& $dotnet publish (Join-Path $root "src\TaskleistenStarter.AdminHelper\TaskleistenStarter.AdminHelper.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o (Join-Path $publishDir "AdminHelper")
if ($LASTEXITCODE -ne 0) { throw "Publish des Admin-Helfers ist fehlgeschlagen." }

Copy-Item (Join-Path $publishDir "AdminHelper\TaskleistenStarter.AdminHelper.exe") $publishDir -Force
New-Item -ItemType Directory -Force -Path (Join-Path $publishDir "SeedIcons") | Out-Null
Copy-Item (Join-Path $root "assets\*.ico") (Join-Path $publishDir "SeedIcons") -Force
Copy-Item (Join-Path $root "assets\*.ico") $publishDir -Force
New-Item -ItemType Directory -Force -Path (Join-Path $publishDir "Assets") | Out-Null
Copy-Item (Join-Path $root "assets\app.ico") (Join-Path $publishDir "Assets\app.ico") -Force
Copy-Item (Join-Path $root "README.md") $publishDir -Force
Copy-Item (Join-Path $root "scripts\Install.ps1") $publishDir -Force
Write-Host "Fertig: $publishDir"
