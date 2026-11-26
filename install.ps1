$ErrorActionPreference = "Stop"

$sameDirExe = Join-Path $PSScriptRoot "DriverPulse.exe"
$distDirExe = Join-Path $PSScriptRoot "dist\DriverPulse.exe"

if (Test-Path $sameDirExe) {
    $sourceExe = $sameDirExe
} elseif (Test-Path $distDirExe) {
    $sourceExe = $distDirExe
} else {
    Write-Host "Building DriverPulse.exe first..." -ForegroundColor Yellow
    & (Join-Path $PSScriptRoot "build.ps1")
    $sourceExe = $distDirExe
}

$installDir = Join-Path $env:LOCALAPPDATA "DriverPulse"
if (-not (Test-Path $installDir)) {
    New-Item -ItemType Directory -Path $installDir | Out-Null
}

$targetExe = Join-Path $installDir "DriverPulse.exe"
Copy-Item -Path $sourceExe -Destination $targetExe -Force

$wsh = New-Object -ComObject WScript.Shell

# Desktop shortcut
$desktopShortcutPath = Join-Path ([Environment]::GetFolderPath("Desktop")) "DriverPulse.lnk"
$desktopShortcut = $wsh.CreateShortcut($desktopShortcutPath)
$desktopShortcut.TargetPath = $targetExe
$desktopShortcut.WorkingDirectory = $installDir
$desktopShortcut.Description = "Scan PC hardware and update drivers"
$desktopShortcut.Save()

# Start Menu shortcut
$startMenuDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
$startShortcutPath = Join-Path $startMenuDir "DriverPulse.lnk"
$startShortcut = $wsh.CreateShortcut($startShortcutPath)
$startShortcut.TargetPath = $targetExe
$startShortcut.WorkingDirectory = $installDir
$startShortcut.Description = "Scan PC hardware and update drivers"
$startShortcut.Save()

Write-Host "Installed to: $targetExe" -ForegroundColor Green
Write-Host "Created Desktop and Start Menu shortcuts." -ForegroundColor Green
Write-Host "Launching DriverPulse to scan your PC hardware..." -ForegroundColor Cyan

Start-Process -FilePath $targetExe
