using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Windows.Media;

namespace DriverUtility
{
    public static class HardwareScanner
    {
        public static readonly Brush BlueStatusBrush = CreateFrozenBrush("#2B4DD4");
        public static readonly Brush GreenStatusBrush = CreateFrozenBrush("#1D8348");
        public static readonly Brush RedStatusBrush = CreateFrozenBrush("#D93025");
        public static readonly Brush GrayStatusBrush = CreateFrozenBrush("#5F6368");

        private static Brush CreateFrozenBrush(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        public static SystemSummary GetSystemSummary()
        {
            var summary = new SystemSummary
            {
                OsName = "Windows",
                CpuName = "Unknown Processor",
                MotherboardVendor = "Unknown",
                MotherboardModel = "Motherboard",
                BiosVersion = "--",
                SystemBrand = "PC"
            };

            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Caption FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        summary.OsName = SafeStr(obj["Caption"]).Replace("Microsoft ", "").Trim();
                        break;
                    }
                }
            }
            catch { }

            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        summary.CpuName = SafeStr(obj["Name"]).Trim();
                        break;
                    }
                }
            }
            catch { }

            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        summary.MotherboardVendor = SafeStr(obj["Manufacturer"]).Trim();
                        summary.MotherboardModel = SafeStr(obj["Product"]).Trim();
                        break;
                    }
                }
            }
            catch { }

            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string sysMan = SafeStr(obj["Manufacturer"]).Trim();
                        if (string.IsNullOrEmpty(summary.MotherboardVendor) || summary.MotherboardVendor == "Unknown")
                            summary.MotherboardVendor = sysMan;
                        summary.SystemBrand = NormalizeBrand(summary.MotherboardVendor);
                        break;
                    }
                }
            }
            catch { }

            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        summary.BiosVersion = SafeStr(obj["SMBIOSBIOSVersion"]).Trim();
                        break;
                    }
                }
            }
            catch { }

            return summary;
        }

        public static List<DriverItem> ScanHardwareDrivers(SystemSummary summary)
        {
            var results = new List<DriverItem>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Check for devices with missing or broken drivers (ConfigManagerErrorCode != 0)
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT Name, DeviceID, Manufacturer, ConfigManagerErrorCode, PNPClass FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string name = SafeStr(obj["Name"]);
                        string devId = SafeStr(obj["DeviceID"]);
                        string mfg = SafeStr(obj["Manufacturer"]);
                        uint errCode = 0;
                        try { errCode = Convert.ToUInt32(obj["ConfigManagerErrorCode"]); } catch { }

                        if (string.IsNullOrWhiteSpace(name)) name = "Unknown Hardware Device";
                        if (seenNames.Contains(name)) continue;
                        seenNames.Add(name);

                        results.Add(new DriverItem
                        {
                            Id = devId,
                            Name = name,
                            Category = "Missing Driver",
                            Manufacturer = string.IsNullOrWhiteSpace(mfg) ? GuessVendorFromHardwareId(devId) : mfg,
                            HardwareId = devId,
                            InstalledVersion = "None (Error " + errCode + ")",
                            OnlineVersion = "Required",
                            SizeText = "Web",
                            Status = "No Install",
                            StatusBrush = BlueStatusBrush,
                            IsMissingDriver = true,
                            IsSelected = true,
                            DownloadUrl = GetVendorDriverUrl(name, mfg, devId, summary)
                        });
                    }
                }
            }
            catch { }

            // 2. Add Motherboard / Chipset / BIOS entry
            string moboTitle = string.Format("{0} {1} Chipset & BIOS",
                summary.SystemBrand,
                string.IsNullOrWhiteSpace(summary.MotherboardModel) ? "Motherboard" : summary.MotherboardModel).Trim();
            results.Add(new DriverItem
            {
                Id = "MOTHERBOARD_BASEBOARD",
                Name = moboTitle,
                Category = "Motherboard",
                Manufacturer = summary.MotherboardVendor,
                HardwareId = summary.MotherboardModel,
                InstalledVersion = summary.BiosVersion,
                OnlineVersion = string.IsNullOrWhiteSpace(summary.BiosVersion) ? "--" : summary.BiosVersion,
                SizeText = "Web",
                Status = "Installed",
                StatusBrush = BlueStatusBrush,
                IsSelected = false,
                DownloadUrl = GetMotherboardSupportUrl(summary.MotherboardVendor, summary.MotherboardModel)
            });

            // 3. Scan key signed drivers (GPU, Chipset, Network, Wi-Fi, Bluetooth, Audio, Storage)
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT DeviceName, Manufacturer, DriverVersion, DriverDate, DeviceID, DeviceClass FROM Win32_PnPSignedDriver"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string devName = SafeStr(obj["DeviceName"]).Trim();
                        string devClass = SafeStr(obj["DeviceClass"]).Trim().ToUpperInvariant();
                        string mfg = SafeStr(obj["Manufacturer"]).Trim();
                        string ver = SafeStr(obj["DriverVersion"]).Trim();
                        string devId = SafeStr(obj["DeviceID"]).Trim();
                        string dateRaw = SafeStr(obj["DriverDate"]).Trim();

                        if (string.IsNullOrWhiteSpace(devName)) continue;

                        string category = ClassifyDevice(devName, devClass);
                        if (category == null) continue;

                        // Skip generic Microsoft virtual/inbox devices unless it's a primary GPU/Audio/Net
                        if (IsGenericMicrosoftInbox(devName, mfg)) continue;

                        if (seenNames.Contains(devName)) continue;
                        seenNames.Add(devName);

                        string formattedDate = FormatWmiDate(dateRaw);
                        bool isOldDriver = IsDriverOlderThanYears(dateRaw, 2);

                        results.Add(new DriverItem
                        {
                            Id = devId,
                            Name = devName,
                            Category = category,
                            Manufacturer = string.IsNullOrWhiteSpace(mfg) ? GuessVendorFromHardwareId(devId) : mfg,
                            HardwareId = devId,
                            InstalledVersion = string.IsNullOrWhiteSpace(ver) ? "--" : ver,
                            OnlineVersion = string.IsNullOrWhiteSpace(ver) ? "--" : ver,
                            DriverDate = formattedDate,
                            SizeText = "Web",
                            Status = isOldDriver ? "Check Update" : "Installed",
                            StatusBrush = isOldDriver ? RedStatusBrush : BlueStatusBrush,
                            IsSelected = isOldDriver,
                            DownloadUrl = GetVendorDriverUrl(devName, mfg, devId, summary)
                        });
                    }
                }
            }
            catch { }

            // Sort: Missing drivers first, then GPU, Chipset, Network, Wi-Fi, Bluetooth, Audio, Motherboard
            var order = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "Missing Driver", 0 },
                { "GPU", 1 },
                { "Chipset", 2 },
                { "Motherboard", 3 },
                { "Network", 4 },
                { "Wi-Fi", 5 },
                { "Bluetooth", 6 },
                { "Audio", 7 },
                { "Storage", 8 }
            };

            return results
                .OrderBy(r => order.ContainsKey(r.Category) ? order[r.Category] : 99)
                .ThenBy(r => r.Name)
                .ToList();
        }

        private static string ClassifyDevice(string name, string devClass)
        {
            string lower = name.ToLowerInvariant();

            if (devClass == "DISPLAY") return "GPU";
            if (devClass == "BLUETOOTH" || lower.Contains("bluetooth")) return "Bluetooth";
            if (devClass == "NET")
            {
                if (lower.Contains("wi-fi") || lower.Contains("wifi") || lower.Contains("wireless") || lower.Contains("wlan") || lower.Contains("802.11"))
                    return "Wi-Fi";
                if (lower.Contains("ethernet") || lower.Contains("gigabit") || lower.Contains("pcie") || lower.Contains("family controller") || lower.Contains("lan") || lower.Contains("realtek") || lower.Contains("intel"))
                    return "Network";
                return null;
            }
            if (devClass == "MEDIA" || devClass == "AUDIOENDPOINT")
            {
                if (lower.Contains("realtek") || lower.Contains("nvidia") || lower.Contains("amd") || lower.Contains("intel") || lower.Contains("sound") || lower.Contains("audio"))
                    return "Audio";
                return null;
            }
            if (lower.Contains("chipset") || lower.Contains("pci express root") || lower.Contains("smbus") || lower.Contains("management engine") || lower.Contains("amd gpio") || lower.Contains("intel(r) serial io"))
            {
                if (lower.Contains("chipset") || lower.Contains("management engine") || lower.Contains("smbus"))
                    return "Chipset";
            }
            if (devClass == "SCSIADAPTER" && (lower.Contains("nvme") || lower.Contains("raid") || lower.Contains("ahci") || lower.Contains("samsung") || lower.Contains("amd") || lower.Contains("intel")))
            {
                return "Storage";
            }

            return null;
        }

        private static bool IsGenericMicrosoftInbox(string name, string mfg)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("wan miniport") || n.Contains("kernel debug") || n.Contains("virtual") || n.Contains("hyper-v") || n.Contains("tap-windows") || n.Contains("loopback"))
                return true;
            if (mfg.Equals("Microsoft", StringComparison.OrdinalIgnoreCase) && !n.Contains("basic display"))
            {
                // Keep Microsoft Basic Display Adapter because it means GPU driver is missing!
                if (n.Contains("standard") || n.Contains("generic") || n.Contains("high definition audio device"))
                    return false;
                return true;
            }
            return false;
        }

        public static string NormalizeBrand(string vendor)
        {
            if (string.IsNullOrWhiteSpace(vendor)) return "PC";
            string v = vendor.ToUpperInvariant();
            if (v.Contains("MICRO-STAR") || v.Contains("MSI")) return "MSI";
            if (v.Contains("ASUSTEK") || v.Contains("ASUS")) return "ASUS";
            if (v.Contains("GIGABYTE")) return "GIGABYTE";
            if (v.Contains("ASROCK")) return "ASRock";
            if (v.Contains("DELL")) return "Dell";
            if (v.Contains("HEWLETT") || v.Contains("HP")) return "HP";
            if (v.Contains("LENOVO")) return "Lenovo";
            if (v.Contains("ACER")) return "Acer";
            if (v.Contains("INTEL")) return "Intel";
            if (v.Contains("AMD")) return "AMD";
            return vendor.Split(' ')[0];
        }

        private static string GuessVendorFromHardwareId(string hwId)
        {
            if (string.IsNullOrEmpty(hwId)) return "Unknown";
            string h = hwId.ToUpperInvariant();
            if (h.Contains("VEN_10DE")) return "NVIDIA";
            if (h.Contains("VEN_1002") || h.Contains("VEN_1022")) return "AMD";
            if (h.Contains("VEN_8086")) return "Intel";
            if (h.Contains("VEN_10EC")) return "Realtek";
            if (h.Contains("VEN_14C3")) return "MediaTek";
            if (h.Contains("VEN_17CB")) return "Qualcomm";
            if (h.Contains("VEN_14E4")) return "Broadcom";
            return "Unknown";
        }

        public static string GetVendorDriverUrl(string name, string mfg, string hwId, SystemSummary summary)
        {
            string combined = ((name ?? "") + " " + (mfg ?? "") + " " + (hwId ?? "")).ToUpperInvariant();

            if (combined.Contains("NVIDIA") || combined.Contains("VEN_10DE"))
                return "https://www.nvidia.com/Download/index.aspx";
            if (combined.Contains("AMD") || combined.Contains("RADEON") || combined.Contains("RYZEN") || combined.Contains("VEN_1002") || combined.Contains("VEN_1022"))
                return "https://www.amd.com/en/support/download/drivers.html";
            if (combined.Contains("INTEL") || combined.Contains("VEN_8086"))
                return "https://www.intel.com/content/www/us/en/support/detect.html";
            if (combined.Contains("REALTEK") || combined.Contains("VEN_10EC"))
                return "https://www.realtek.com/Download/List?cate_id=584";
            if (combined.Contains("MEDIATEK") || combined.Contains("VEN_14C3"))
                return GetMotherboardSupportUrl(summary.MotherboardVendor, summary.MotherboardModel);

            return GetMotherboardSupportUrl(summary.MotherboardVendor, summary.MotherboardModel);
        }

        public static string GetMotherboardSupportUrl(string vendor, string model)
        {
            string v = (vendor ?? "").ToUpperInvariant();
            string query = Uri.EscapeDataString((vendor + " " + model + " drivers").Trim());

            if (v.Contains("MSI") || v.Contains("MICRO-STAR"))
                return "https://www.msi.com/support/download/mb?q=" + Uri.EscapeDataString(model ?? "");
            if (v.Contains("ASUS"))
                return "https://www.asus.com/support/download-center/";
            if (v.Contains("GIGABYTE"))
                return "https://www.gigabyte.com/Support/Consumer/Download";
            if (v.Contains("ASROCK"))
                return "https://www.asrock.com/support/index.asp?cat=Drivers";
            if (v.Contains("DELL"))
                return "https://www.dell.com/support/home/en-us";
            if (v.Contains("HP") || v.Contains("HEWLETT"))
                return "https://support.hp.com/us-en/drivers";
            if (v.Contains("LENOVO"))
                return "https://pcsupport.lenovo.com/";

            return "https://www.google.com/search?q=" + query;
        }

        private static string FormatWmiDate(string wmiDate)
        {
            if (string.IsNullOrEmpty(wmiDate) || wmiDate.Length < 8) return "--";
            return string.Format("{0}-{1}-{2}", wmiDate.Substring(0, 4), wmiDate.Substring(4, 2), wmiDate.Substring(6, 2));
        }

        private static bool IsDriverOlderThanYears(string wmiDate, int years)
        {
            if (string.IsNullOrEmpty(wmiDate) || wmiDate.Length < 8) return false;
            int y, m, d;
            if (int.TryParse(wmiDate.Substring(0, 4), out y) &&
                int.TryParse(wmiDate.Substring(4, 2), out m) &&
                int.TryParse(wmiDate.Substring(6, 2), out d))
            {
                try
                {
                    var dt = new DateTime(y, m, d);
                    return (DateTime.Now - dt).TotalDays > (years * 365);
                }
                catch { }
            }
            return false;
        }

        private static string SafeStr(object val)
        {
            return val == null ? "" : val.ToString();
        }

        public static List<SpecGroup> GetFullPcSpecs()
        {
            var groups = new List<SpecGroup>();

            // 1. Processor
            var cpuGroup = new SpecGroup { Title = "Processor (CPU)" };
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, SocketDesignation FROM Win32_Processor"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        cpuGroup.Items.Add(new SpecItem { Label = "Model", Value = SafeStr(obj["Name"]).Trim() });
                        cpuGroup.Items.Add(new SpecItem
                        {
                            Label = "Cores / Threads",
                            Value = string.Format("{0} Cores / {1} Threads", SafeStr(obj["NumberOfCores"]), SafeStr(obj["NumberOfLogicalProcessors"]))
                        });
                        double mhz = 0;
                        double.TryParse(SafeStr(obj["MaxClockSpeed"]), out mhz);
                        if (mhz > 0)
                        {
                            cpuGroup.Items.Add(new SpecItem { Label = "Max Clock", Value = string.Format("{0:0.00} GHz", mhz / 1000.0) });
                        }
                        string socket = SafeStr(obj["SocketDesignation"]).Trim();
                        if (!string.IsNullOrEmpty(socket))
                        {
                            cpuGroup.Items.Add(new SpecItem { Label = "Socket", Value = socket });
                        }
                        break;
                    }
                }
            }
            catch { }
            if (cpuGroup.Items.Count > 0) groups.Add(cpuGroup);

            // 2. Memory (RAM)
            var ramGroup = new SpecGroup { Title = "Memory (RAM)" };
            try
            {
                double totalBytes = 0;
                var sticks = new List<string>();
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT Capacity, Speed, Manufacturer, PartNumber, DeviceLocator FROM Win32_PhysicalMemory"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        double cap = 0;
                        double.TryParse(SafeStr(obj["Capacity"]), out cap);
                        totalBytes += cap;
                        double gb = cap / (1024.0 * 1024.0 * 1024.0);
                        string spd = SafeStr(obj["Speed"]).Trim();
                        string mfg = SafeStr(obj["Manufacturer"]).Trim();
                        string loc = SafeStr(obj["DeviceLocator"]).Trim();
                        sticks.Add(string.Format("{0:0.#} GB @ {1} MHz ({2}{3})",
                            gb,
                            string.IsNullOrEmpty(spd) ? "--" : spd,
                            string.IsNullOrEmpty(mfg) ? "RAM" : mfg,
                            string.IsNullOrEmpty(loc) ? "" : " • " + loc));
                    }
                }
                if (totalBytes > 0)
                {
                    ramGroup.Items.Add(new SpecItem
                    {
                        Label = "Total Installed",
                        Value = string.Format("{0:0.#} GB ({1} module{2})",
                            totalBytes / (1024.0 * 1024.0 * 1024.0),
                            sticks.Count,
                            sticks.Count == 1 ? "" : "s")
                    });
                    for (int i = 0; i < sticks.Count; i++)
                    {
                        ramGroup.Items.Add(new SpecItem { Label = "Slot " + (i + 1), Value = sticks[i] });
                    }
                }
            }
            catch { }
            if (ramGroup.Items.Count > 0) groups.Add(ramGroup);

            // 3. Graphics (GPU)
            var gpuGroup = new SpecGroup { Title = "Graphics (GPU)" };
            try
            {
                int idx = 1;
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT Name, AdapterRAM, DriverVersion, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string name = SafeStr(obj["Name"]).Trim();
                        if (string.IsNullOrEmpty(name)) continue;

                        double vramBytes = 0;
                        double.TryParse(SafeStr(obj["AdapterRAM"]), out vramBytes);
                        string vramStr = vramBytes > 0 ? string.Format("{0:0.##} GB", vramBytes / (1024.0 * 1024.0 * 1024.0)) : "--";

                        string resW = SafeStr(obj["CurrentHorizontalResolution"]);
                        string resH = SafeStr(obj["CurrentVerticalResolution"]);
                        string hz = SafeStr(obj["CurrentRefreshRate"]);
                        string displayInfo = (!string.IsNullOrEmpty(resW) && !string.IsNullOrEmpty(resH))
                            ? string.Format(" • {0}x{1} @ {2} Hz", resW, resH, string.IsNullOrEmpty(hz) ? "60" : hz)
                            : "";

                        gpuGroup.Items.Add(new SpecItem
                        {
                            Label = "Adapter " + idx++,
                            Value = string.Format("{0} (VRAM: {1} • Driver {2}{3})",
                                name, vramStr, SafeStr(obj["DriverVersion"]).Trim(), displayInfo)
                        });
                    }
                }
            }
            catch { }
            if (gpuGroup.Items.Count > 0) groups.Add(gpuGroup);

            // 4. Motherboard & BIOS
            var moboGroup = new SpecGroup { Title = "Motherboard & BIOS" };
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Product, Version FROM Win32_BaseBoard"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        moboGroup.Items.Add(new SpecItem { Label = "Manufacturer", Value = SafeStr(obj["Manufacturer"]).Trim() });
                        moboGroup.Items.Add(new SpecItem { Label = "Model", Value = SafeStr(obj["Product"]).Trim() });
                        break;
                    }
                }
                using (var searcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion, ReleaseDate, Manufacturer FROM Win32_BIOS"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        moboGroup.Items.Add(new SpecItem
                        {
                            Label = "BIOS Version",
                            Value = string.Format("{0} ({1})", SafeStr(obj["SMBIOSBIOSVersion"]).Trim(), FormatWmiDate(SafeStr(obj["ReleaseDate"])))
                        });
                        break;
                    }
                }
            }
            catch { }
            if (moboGroup.Items.Count > 0) groups.Add(moboGroup);

            // 5. Storage Drives
            var diskGroup = new SpecGroup { Title = "Storage Drives" };
            try
            {
                int dIdx = 1;
                using (var searcher = new ManagementObjectSearcher("SELECT Model, InterfaceType, Size, MediaType FROM Win32_DiskDrive"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string model = SafeStr(obj["Model"]).Trim();
                        double sizeBytes = 0;
                        double.TryParse(SafeStr(obj["Size"]), out sizeBytes);
                        double gb = sizeBytes / (1000.0 * 1000.0 * 1000.0);
                        string iface = SafeStr(obj["InterfaceType"]).Trim();
                        diskGroup.Items.Add(new SpecItem
                        {
                            Label = "Drive " + dIdx++,
                            Value = string.Format("{0} ({1:0.#} GB • {2})", model, gb, string.IsNullOrEmpty(iface) ? "Disk" : iface)
                        });
                    }
                }
            }
            catch { }
            if (diskGroup.Items.Count > 0) groups.Add(diskGroup);

            // 6. Network Adapters
            var netGroup = new SpecGroup { Title = "Network" };
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT Name, MACAddress, Speed, PhysicalAdapter FROM Win32_NetworkAdapter WHERE PhysicalAdapter = True"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string name = SafeStr(obj["Name"]).Trim();
                        string mac = SafeStr(obj["MACAddress"]).Trim();
                        double bps = 0;
                        double.TryParse(SafeStr(obj["Speed"]), out bps);
                        string speedStr = bps > 0 ? string.Format(" • {0:0} Mbps", bps / 1000000.0) : "";
                        netGroup.Items.Add(new SpecItem
                        {
                            Label = "Adapter",
                            Value = string.Format("{0}{1}{2}", name, string.IsNullOrEmpty(mac) ? "" : " • MAC " + mac, speedStr)
                        });
                    }
                }
            }
            catch { }
            if (netGroup.Items.Count > 0) groups.Add(netGroup);

            // 7. Operating System
            var osGroup = new SpecGroup { Title = "Operating System" };
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT Caption, Version, BuildNumber, OSArchitecture, CSName, LastBootUpTime FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        osGroup.Items.Add(new SpecItem { Label = "Edition", Value = SafeStr(obj["Caption"]).Replace("Microsoft ", "").Trim() });
                        osGroup.Items.Add(new SpecItem
                        {
                            Label = "Version / Build",
                            Value = string.Format("{0} (Build {1}) • {2}",
                                SafeStr(obj["Version"]).Trim(),
                                SafeStr(obj["BuildNumber"]).Trim(),
                                SafeStr(obj["OSArchitecture"]).Trim())
                        });
                        osGroup.Items.Add(new SpecItem { Label = "PC Name", Value = SafeStr(obj["CSName"]).Trim() });
                        break;
                    }
                }
            }
            catch { }
            if (osGroup.Items.Count > 0) groups.Add(osGroup);

            return groups;
        }
    }
}
