$ErrorActionPreference = "Stop"

$distDir = Join-Path $PSScriptRoot "dist"
$appExe = Join-Path $distDir "DriverPulse.exe"
$setupExe = Join-Path $distDir "DriverPulse-Setup.exe"
$installScript = Join-Path $PSScriptRoot "install.ps1"

if (-not (Test-Path $appExe)) {
    & (Join-Path $PSScriptRoot "build.ps1")
}

$stageDir = Join-Path $env:TEMP "DriverPulseStage"
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir | Out-Null

Copy-Item $appExe (Join-Path $stageDir "DriverPulse.exe") -Force
Copy-Item $installScript (Join-Path $stageDir "install.ps1") -Force

$sedPath = Join-Path $stageDir "DriverPulse-Setup.sed"

$sedContent = @"
[Version]
Class=IEXPRESS
SEDVersion=3
[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=0
HideExtractAnimation=1
UseLongFileName=1
InsideCompressed=0
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=N
InstallPrompt=Install DriverPulse and scan your PC hardware for driver updates?
DisplayLicense=
FinishMessage=
TargetName=$setupExe
FriendlyName=DriverPulse Setup
AppLaunched=powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File install.ps1
PostInstallCmd=<None>
AdminQuietInstCmd=
UserQuietInstCmd=
SourceFiles=SourceFiles
[Strings]
FILE0="DriverPulse.exe"
FILE1="install.ps1"
[SourceFiles]
SourceFiles0=$stageDir\
[SourceFiles0]
%FILE0%=
%FILE1%=
"@

[System.IO.File]::WriteAllText($sedPath, $sedContent, [System.Text.Encoding]::ASCII)

$proc = Start-Process -FilePath "C:\Windows\System32\iexpress.exe" -ArgumentList "/N `"$sedPath`"" -Wait -PassThru
Remove-Item $stageDir -Recurse -Force -ErrorAction SilentlyContinue

if ($proc.ExitCode -ne 0 -or -not (Test-Path $setupExe)) {
    throw "IExpress failed with exit code $($proc.ExitCode)"
}

$sizeKb = [Math]::Round((Get-Item $setupExe).Length / 1KB, 1)
Write-Host "Successfully built installer: $setupExe ($sizeKb KB)" -ForegroundColor Green
