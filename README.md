# PC Hardware & Driver Utility

A lightweight, native Windows desktop application (with zero external runtime dependencies) that scans your PC's hardware upon installation and helps you download and install the latest drivers for your GPU, motherboard/chipset, network, Wi-Fi, Bluetooth, audio, and storage devices.

## Features
- **Automatic Hardware Scan**: Detects your motherboard/OEM, BIOS version, CPU, GPU, Network/Wi-Fi, Bluetooth, Audio, Storage controllers, and any devices with missing/broken drivers (`ConfigManagerErrorCode != 0`).
- **Windows Update Driver Integration**: Searches Windows Update (`Microsoft.Update.Session`) for official online driver updates, showing the online version, download size, and supporting direct download & installation.
- **Official Vendor Support Links**: Maps hardware Vendor IDs (`PCI\VEN_...`, `USB\VID_...`) and motherboard manufacturers (MSI, ASUS, Gigabyte, ASRock, Dell, HP, Lenovo, NVIDIA, AMD, Intel, Realtek) to their official driver download pages.
- **Clean Installer-Style UI**: Features a hardware checklist, `Select All` toggle, hover tooltips with Hardware IDs and installed driver dates, and a one-click `Install` action.

## Quick Start

### 1. Build from Source
Requires Windows 10/11 (uses the built-in .NET Framework 4.x C# compiler `csc.exe`):
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
This produces `dist\DriverUtility.exe`.

### 2. Install & Run on Your PC
Double-click `Install-DriverUtility.bat` (or run `install.ps1`). It will:
1. Install `DriverUtility.exe` to `%LocalAppData%\DriverUtility\`
2. Add **Driver Utility** shortcuts to your Desktop and Start Menu
3. Automatically launch the app and scan your hardware

> **Tip:** To install driver updates directly through Windows Update, right-click **Driver Utility** and choose **Run as administrator**.
