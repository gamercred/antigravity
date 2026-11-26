using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Media;

namespace DriverUtility
{
    public class SystemSummary
    {
        public string OsName { get; set; }
        public string CpuName { get; set; }
        public string MotherboardVendor { get; set; }
        public string MotherboardModel { get; set; }
        public string BiosVersion { get; set; }
        public string SystemBrand { get; set; }
    }

    public class SpecItem
    {
        public string Label { get; set; }
        public string Value { get; set; }
    }

    public class SpecGroup
    {
        public string Title { get; set; }
        public List<SpecItem> Items { get; set; }

        public SpecGroup()
        {
            Items = new List<SpecItem>();
        }
    }

    public class DriverItem : INotifyPropertyChanged
    {
        private bool _isSelected;
        private string _onlineVersion;
        private string _sizeText;
        private string _status;
        private Brush _statusBrush;
        private Brush _statusBackground;

        public string Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public string Manufacturer { get; set; }
        public string HardwareId { get; set; }
        public string InstalledVersion { get; set; }
        public string DriverDate { get; set; }
        public string DownloadUrl { get; set; }
        public bool IsMissingDriver { get; set; }
        public bool HasWindowsUpdate { get; set; }
        public object WindowsUpdateObject { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged("IsSelected");
                }
            }
        }

        public string OnlineVersion
        {
            get { return _onlineVersion; }
            set
            {
                if (_onlineVersion != value)
                {
                    _onlineVersion = value;
                    OnPropertyChanged("OnlineVersion");
                }
            }
        }

        public string SizeText
        {
            get { return _sizeText; }
            set
            {
                if (_sizeText != value)
                {
                    _sizeText = value;
                    OnPropertyChanged("SizeText");
                }
            }
        }

        public string Status
        {
            get { return _status; }
            set
            {
                if (_status != value)
                {
                    _status = value;
                    OnPropertyChanged("Status");
                }
            }
        }

        public Brush StatusBrush
        {
            get { return _statusBrush; }
            set
            {
                if (_statusBrush != value)
                {
                    _statusBrush = value;
                    OnPropertyChanged("StatusBrush");
                }
            }
        }

        public Brush StatusBackground
        {
            get { return _statusBackground ?? Brushes.Transparent; }
            set
            {
                if (_statusBackground != value)
                {
                    _statusBackground = value;
                    OnPropertyChanged("StatusBackground");
                }
            }
        }

        public string DetailTooltip
        {
            get
            {
                return string.Format(
                    "Category: {0}\nManufacturer: {1}\nInstalled Ver: {2}\nDriver Date: {3}\nHardware ID: {4}\nSource: {5}",
                    Category ?? "Hardware",
                    Manufacturer ?? "Unknown",
                    string.IsNullOrEmpty(InstalledVersion) ? "Not Installed" : InstalledVersion,
                    string.IsNullOrEmpty(DriverDate) ? "--" : DriverDate,
                    string.IsNullOrEmpty(HardwareId) ? "--" : HardwareId,
                    HasWindowsUpdate ? "Windows Update (Direct Install)" : (DownloadUrl ?? "Official Vendor Page")
                );
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propName)
        {
            var handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propName));
            }
        }
    }
}
