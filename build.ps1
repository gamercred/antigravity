$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$outDir = Join-Path $PSScriptRoot "dist"
$outExe = Join-Path $outDir "DriverUtility.exe"

if (-not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir | Out-Null
}

& $csc `
    /nologo `
    /target:winexe `
    /platform:anycpu `
    /optimize+ `
    /out:$outExe `
    /reference:"System.dll" `
    /reference:"System.Core.dll" `
    /reference:"System.Management.dll" `
    /reference:"System.Xaml.dll" `
    /reference:"Microsoft.CSharp.dll" `
    /reference:"$wpfDir\WindowsBase.dll" `
    /reference:"$wpfDir\PresentationCore.dll" `
    /reference:"$wpfDir\PresentationFramework.dll" `
    "$PSScriptRoot\src\Models.cs" `
    "$PSScriptRoot\src\HardwareScanner.cs" `
    "$PSScriptRoot\src\WindowsUpdateChecker.cs" `
    "$PSScriptRoot\src\MainWindow.cs"

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Successfully built: $outExe" -ForegroundColor Green
