using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace DriverUtility
{
    public class WindowsUpdateDriverInfo
    {
        public string Title { get; set; }
        public string DriverModel { get; set; }
        public string Manufacturer { get; set; }
        public string Version { get; set; }
        public string HardwareId { get; set; }
        public double SizeMb { get; set; }
        public object RawUpdate { get; set; }
    }

    public static class WindowsUpdateChecker
    {
        public static Task<List<WindowsUpdateDriverInfo>> SearchDriverUpdatesAsync()
        {
            return Task.Run(() =>
            {
                var found = new List<WindowsUpdateDriverInfo>();
                try
                {
                    Type sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
                    if (sessionType == null) return found;

                    dynamic session = Activator.CreateInstance(sessionType);
                    dynamic searcher = session.CreateUpdateSearcher();
                    searcher.Online = true;
                    dynamic searchResult = searcher.Search("IsInstalled=0 and Type='Driver'");

                    int count = (int)searchResult.Updates.Count;
                    for (int i = 0; i < count; i++)
                    {
                        dynamic upd = searchResult.Updates.Item(i);
                        string title = SafeDynStr(upd, "Title");
                        string driverModel = SafeDynStr(upd, "DriverModel");
                        string driverMfg = SafeDynStr(upd, "DriverManufacturer");
                        string driverVer = SafeDynStr(upd, "DriverVerVersion");
                        string hwId = SafeDynStr(upd, "DriverHardwareID");

                        double sizeBytes = 0;
                        try { sizeBytes = Convert.ToDouble(upd.MaxDownloadSize); } catch { }
                        double sizeMb = sizeBytes / (1024.0 * 1024.0);

                        found.Add(new WindowsUpdateDriverInfo
                        {
                            Title = title,
                            DriverModel = driverModel,
                            Manufacturer = driverMfg,
                            Version = driverVer,
                            HardwareId = hwId,
                            SizeMb = sizeMb,
                            RawUpdate = upd
                        });
                    }
                }
                catch
                {
                    // Windows Update service may be disabled or offline; fail gracefully
                }
                return found;
            });
        }

        public static void MergeUpdatesIntoList(IList<DriverItem> items, List<WindowsUpdateDriverInfo> updates)
        {
            if (updates == null || updates.Count == 0) return;

            foreach (var upd in updates)
            {
                string ver = string.IsNullOrWhiteSpace(upd.Version) ? "Latest" : upd.Version;
                string sizeStr = upd.SizeMb > 0.1 ? string.Format("{0:0.0} MB", upd.SizeMb) : "WU";

                DriverItem match = null;
                if (!string.IsNullOrWhiteSpace(upd.HardwareId))
                {
                    match = items.FirstOrDefault(x =>
                        !string.IsNullOrWhiteSpace(x.HardwareId) &&
                        (x.HardwareId.IndexOf(upd.HardwareId, StringComparison.OrdinalIgnoreCase) >= 0 ||
                         upd.HardwareId.IndexOf(x.HardwareId, StringComparison.OrdinalIgnoreCase) >= 0 ||
                         ShareSameVendorDevice(x.HardwareId, upd.HardwareId)));
                }

                if (match == null && !string.IsNullOrWhiteSpace(upd.DriverModel))
                {
                    match = items.FirstOrDefault(x =>
                        !string.IsNullOrWhiteSpace(x.Name) &&
                        (x.Name.IndexOf(upd.DriverModel, StringComparison.OrdinalIgnoreCase) >= 0 ||
                         upd.DriverModel.IndexOf(x.Name, StringComparison.OrdinalIgnoreCase) >= 0));
                }

                if (match != null)
                {
                    match.OnlineVersion = ver;
                    match.SizeText = sizeStr;
                    match.Status = match.IsMissingDriver ? "No Install" : "Update Available";
                    match.StatusBrush = HardwareScanner.BlueStatusBrush;
                    match.HasWindowsUpdate = true;
                    match.WindowsUpdateObject = upd.RawUpdate;
                    match.IsSelected = true;
                }
                else
                {
                    string displayName = !string.IsNullOrWhiteSpace(upd.DriverModel)
                        ? upd.DriverModel
                        : upd.Title;

                    items.Insert(0, new DriverItem
                    {
                        Id = upd.HardwareId ?? displayName,
                        Name = displayName,
                        Category = "Windows Update",
                        Manufacturer = upd.Manufacturer,
                        HardwareId = upd.HardwareId,
                        InstalledVersion = "--",
                        OnlineVersion = ver,
                        SizeText = sizeStr,
                        Status = "No Install",
                        StatusBrush = HardwareScanner.BlueStatusBrush,
                        HasWindowsUpdate = true,
                        WindowsUpdateObject = upd.RawUpdate,
                        IsSelected = true
                    });
                }
            }
        }

        public static Task<bool> DownloadAndInstallAsync(DriverItem item, Action<string> onStatus)
        {
            return Task.Run(() =>
            {
                try
                {
                    if (item.WindowsUpdateObject == null) return false;

                    Type sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
                    Type collType = Type.GetTypeFromProgID("Microsoft.Update.UpdateColl");
                    if (sessionType == null || collType == null) return false;

                    dynamic session = Activator.CreateInstance(sessionType);
                    dynamic coll = Activator.CreateInstance(collType);
                    coll.Add(item.WindowsUpdateObject);

                    if (onStatus != null) onStatus("Downloading...");
                    dynamic downloader = session.CreateUpdateDownloader();
                    downloader.Updates = coll;
                    dynamic dlResult = downloader.Download();

                    if ((int)dlResult.ResultCode != 2 && (int)dlResult.ResultCode != 3)
                    {
                        return false;
                    }

                    if (onStatus != null) onStatus("Installing...");
                    dynamic installer = session.CreateUpdateInstaller();
                    installer.Updates = coll;
                    dynamic instResult = installer.Install();

                    int code = (int)instResult.ResultCode;
                    return (code == 2 || code == 3);
                }
                catch
                {
                    return false;
                }
            });
        }

        private static bool ShareSameVendorDevice(string hwId1, string hwId2)
        {
            string k1 = ExtractVenDev(hwId1);
            string k2 = ExtractVenDev(hwId2);
            return !string.IsNullOrEmpty(k1) && k1.Equals(k2, StringComparison.OrdinalIgnoreCase);
        }

        private static string ExtractVenDev(string hwId)
        {
            if (string.IsNullOrEmpty(hwId)) return "";
            var m = System.Text.RegularExpressions.Regex.Match(
                hwId,
                @"(VEN_[0-9A-Fa-f]{4}&DEV_[0-9A-Fa-f]{4}|VID_[0-9A-Fa-f]{4}&PID_[0-9A-Fa-f]{4})",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return m.Success ? m.Value : "";
        }

        private static string SafeDynStr(dynamic obj, string prop)
        {
            try
            {
                var val = obj.GetType().InvokeMember(prop, System.Reflection.BindingFlags.GetProperty, null, obj, null);
                return val == null ? "" : val.ToString();
            }
            catch
            {
                return "";
            }
        }
    }
}
