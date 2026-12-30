$ErrorActionPreference = "Stop"

function Get-InstallSource {
    $candidates = @(
        $PSScriptRoot,
        (Join-Path $PSScriptRoot "TaskleistenStarter"),
        (Join-Path (Split-Path -Parent $PSScriptRoot) "dist\TaskleistenStarter")
    )

    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path (Join-Path $candidate "TaskleistenStarter.exe"))) {
            return $candidate
        }
    }

    throw "TaskleistenStarter.exe wurde nicht gefunden. Install.ps1 muss im entpackten Ordner neben TaskleistenStarter.exe liegen. Aktueller Ordner: $PSScriptRoot"
}

function Unblock-InstallFiles([string]$folder) {
    Get-ChildItem -Path $folder -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object {
        try { Unblock-File -Path $_.FullName -ErrorAction Stop } catch { }
    }
}

function Start-InstalledApp([string]$exe, [string]$arguments) {
    $process = Start-Process -FilePath $exe -ArgumentList $arguments -Wait -PassThru -WorkingDirectory (Split-Path -Parent $exe)
    if ($null -eq $process) {
        throw "TaskleistenStarter.exe konnte nicht gestartet werden: $exe"
    }
    return $process.ExitCode
}

$source = Get-InstallSource
Unblock-InstallFiles $source

$target = Join-Path $env:LOCALAPPDATA "Programs\TaskleistenStarter"
New-Item -ItemType Directory -Force -Path $target | Out-Null
try {
    Copy-Item (Join-Path $source "*") $target -Recurse -Force
}
catch {
    throw "Kopieren nach $target ist fehlgeschlagen: $($_.Exception.Message)"
}
Unblock-InstallFiles $target

$startMenu = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
$desktop = [Environment]::GetFolderPath("Desktop")
if ([string]::IsNullOrWhiteSpace($desktop) -or -not (Test-Path $desktop)) {
    throw "Der Desktop-Ordner wurde nicht gefunden: $desktop"
}

$installedExe = Join-Path $target "TaskleistenStarter.exe"
if (-not (Test-Path $installedExe)) {
    throw "Nach dem Kopieren fehlt $installedExe"
}

$errorLog = Join-Path $env:LOCALAPPDATA "TaskleistenStarter\install-last-error.txt"
if (Test-Path $errorLog) {
    Remove-Item $errorLog -Force -ErrorAction SilentlyContinue
}

$shortcutArgs = '--ensure-seeds --create-shortcuts --shortcut-dir "' + $desktop + '"'
try {
    $exitCode = Start-InstalledApp $installedExe $shortcutArgs
}
catch {
    throw "Anlegen der Profil-Verknüpfungen ist fehlgeschlagen: $($_.Exception.Message)"
}

if ($exitCode -ne 0) {
    $detail = "Exitcode $exitCode"
    if (Test-Path $errorLog) {
        $logText = (Get-Content -Path $errorLog -Raw -ErrorAction SilentlyContinue)
        if (-not [string]::IsNullOrWhiteSpace($logText)) {
            $detail = $detail + ". " + $logText.Trim()
        }
    }
    throw "Anlegen der Profil-Verknüpfungen ist fehlgeschlagen: $detail"
}

try {
    $w = New-Object -ComObject WScript.Shell
    $main = $w.CreateShortcut((Join-Path $startMenu "Taskleisten-Starter.lnk"))
    $main.TargetPath = $installedExe
    $main.WorkingDirectory = $target
    $main.Description = "Taskleisten-Starter"
    $main.Save()
}
catch {
    throw "Startmenü-Verknüpfung konnte nicht erzeugt werden: $($_.Exception.Message)"
}

Write-Host ""
Write-Host "Taskleisten-Starter wurde nach $target installiert."
Write-Host "Desktop-Verknüpfungen für Octoplant 1-4, TIA Portal und Service-Programme liegen auf dem Desktop."
Write-Host "Jede Verknüpfung kann einzeln an die Taskleiste angeheftet werden."
Write-Host "Administratorstart ohne erneute Abfrage: in einer Instanz Einstellungen öffnen und 'Admin-Helfer jetzt einrichten' wählen."
