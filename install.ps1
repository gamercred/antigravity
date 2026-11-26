$ErrorActionPreference = "Stop"

$sourceExe = Join-Path $PSScriptRoot "dist\DriverUtility.exe"
if (-not (Test-Path $sourceExe)) {
    Write-Host "Building DriverUtility.exe first..." -ForegroundColor Yellow
    & (Join-Path $PSScriptRoot "build.ps1")
}

$installDir = Join-Path $env:LOCALAPPDATA "DriverUtility"
if (-not (Test-Path $installDir)) {
    New-Item -ItemType Directory -Path $installDir | Out-Null
}

$targetExe = Join-Path $installDir "DriverUtility.exe"
Copy-Item -Path $sourceExe -Destination $targetExe -Force

$wsh = New-Object -ComObject WScript.Shell

# Desktop shortcut
$desktopShortcutPath = Join-Path ([Environment]::GetFolderPath("Desktop")) "Driver Utility.lnk"
$desktopShortcut = $wsh.CreateShortcut($desktopShortcutPath)
$desktopShortcut.TargetPath = $targetExe
$desktopShortcut.WorkingDirectory = $installDir
$desktopShortcut.Description = "Scan PC hardware and download latest drivers"
$desktopShortcut.Save()

# Start Menu shortcut
$startMenuDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
$startShortcutPath = Join-Path $startMenuDir "Driver Utility.lnk"
$startShortcut = $wsh.CreateShortcut($startShortcutPath)
$startShortcut.TargetPath = $targetExe
$startShortcut.WorkingDirectory = $installDir
$startShortcut.Description = "Scan PC hardware and download latest drivers"
$startShortcut.Save()

Write-Host "Installed to: $targetExe" -ForegroundColor Green
Write-Host "Created Desktop and Start Menu shortcuts." -ForegroundColor Green
Write-Host "Launching Driver Utility to scan your PC hardware..." -ForegroundColor Cyan

Start-Process -FilePath $targetExe
