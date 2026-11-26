using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace DriverUtility
{
    public class MainWindow : Window
    {
        private ObservableCollection<DriverItem> _items;
        private SystemSummary _summary;
        private TextBlock _brandText;
        private TextBlock _subTitleText;
        private TextBlock _footerStatusText;
        private CheckBox _selectAllBox;
        private Button _installBtn;
        private Button _rescanBtn;
        private bool _isUpdatingSelectAll;
        private bool _isBusy;

        public MainWindow()
        {
            Title = "PC Hardware & Driver Utility";
            Width = 740;
            Height = 590;
            MinWidth = 640;
            MinHeight = 460;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            ShowInTaskbar = true;

            _items = new ObservableCollection<DriverItem>();
            BuildUi();

            Loaded += async (s, e) => await RunScanAsync();
        }

        private void BuildUi()
        {
            var outerBorder = new Border
            {
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E5E6EA")),
                BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B4B8C0")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Margin = new Thickness(8),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    Direction = 270,
                    ShadowDepth = 3,
                    BlurRadius = 12,
                    Opacity = 0.22
                }
            };

            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(74) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(68) });

            // 1. Header Bar
            var headerGrid = new Grid
            {
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E5E6EA")),
                Margin = new Thickness(28, 0, 20, 0)
            };
            headerGrid.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ChangedButton == MouseButton.Left) DragMove();
            };

            var titleStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Orientation = Orientation.Vertical
            };

            _brandText = new TextBlock
            {
                Text = "DRIVER UTILITY",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 24,
                FontWeight = FontWeights.Black,
                FontStyle = FontStyles.Italic,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#15171A"))
            };

            _subTitleText = new TextBlock
            {
                Text = "Scanning PC hardware & drivers...",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#62666F")),
                Margin = new Thickness(1, 2, 0, 0)
            };

            titleStack.Children.Add(_brandText);
            titleStack.Children.Add(_subTitleText);
            headerGrid.Children.Add(titleStack);

            var headerButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            _rescanBtn = CreateHeaderIconButton("↻ Rescan", 12.5, "#4E525B");
            _rescanBtn.Margin = new Thickness(0, 0, 14, 0);
            _rescanBtn.Click += async (s, e) =>
            {
                if (!_isBusy) await RunScanAsync();
            };

            var closeBtn = CreateHeaderIconButton("✕", 20, "#3C4047");
            closeBtn.Click += (s, e) => Close();

            headerButtons.Children.Add(_rescanBtn);
            headerButtons.Children.Add(closeBtn);
            headerGrid.Children.Add(headerButtons);

            Grid.SetRow(headerGrid, 0);
            rootGrid.Children.Add(headerGrid);

            // 2. Column Header Bar
            var colHeaderBorder = new Border
            {
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D9DBE0")),
                Padding = new Thickness(28, 0, 34, 0)
            };
            var colHeaderGrid = CreateRowColumnsGrid();
            colHeaderGrid.Children.Add(CreateColHeader("Item", 1));
            colHeaderGrid.Children.Add(CreateColHeader("Online Ver.", 2));
            colHeaderGrid.Children.Add(CreateColHeader("Size", 3));
            colHeaderGrid.Children.Add(CreateColHeader("Status", 4));

            colHeaderBorder.Child = colHeaderGrid;
            Grid.SetRow(colHeaderBorder, 1);
            rootGrid.Children.Add(colHeaderBorder);

            // 3. Scrollable List of Hardware & Drivers
            var scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E5E6EA")),
                Padding = new Thickness(28, 6, 18, 6)
            };

            var itemsControl = new ItemsControl
            {
                ItemsSource = _items,
                ItemTemplate = CreateDriverRowTemplate()
            };

            scrollViewer.Content = itemsControl;
            Grid.SetRow(scrollViewer, 2);
            rootGrid.Children.Add(scrollViewer);

            // 4. Dark Footer Bar
            var footerBorder = new Border
            {
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#212329")),
                Padding = new Thickness(28, 0, 28, 0)
            };
            var footerGrid = new Grid();

            var leftFooter = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };

            _selectAllBox = CreateStyledCheckBox();
            _selectAllBox.Click += SelectAllBox_Click;

            var selectAllLabel = new TextBlock
            {
                Text = "Select All",
                Foreground = Brushes.White,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 16, 0),
                Cursor = Cursors.Hand
            };
            selectAllLabel.MouseLeftButtonDown += (s, e) =>
            {
                _selectAllBox.IsChecked = !(_selectAllBox.IsChecked == true);
                SelectAllBox_Click(_selectAllBox, null);
            };

            _footerStatusText = new TextBlock
            {
                Text = "",
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#9AA0AA")),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };

            leftFooter.Children.Add(_selectAllBox);
            leftFooter.Children.Add(selectAllLabel);
            leftFooter.Children.Add(_footerStatusText);

            _installBtn = CreateGradientInstallButton();
            _installBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _installBtn.VerticalAlignment = VerticalAlignment.Center;
            _installBtn.Click += async (s, e) => await InstallSelectedAsync();

            footerGrid.Children.Add(leftFooter);
            footerGrid.Children.Add(_installBtn);

            footerBorder.Child = footerGrid;
            Grid.SetRow(footerBorder, 3);
            rootGrid.Children.Add(footerBorder);

            outerBorder.Child = rootGrid;
            Content = outerBorder;
        }

        private Grid CreateRowColumnsGrid()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(85) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            return g;
        }

        private TextBlock CreateColHeader(string text, int col)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12.5,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#555962")),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tb, col);
            return tb;
        }

        private DataTemplate CreateDriverRowTemplate()
        {
            var template = new DataTemplate(typeof(DriverItem));

            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.HeightProperty, 44.0);
            borderFactory.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            borderFactory.SetBinding(Border.ToolTipProperty, new Binding("DetailTooltip"));

            var gridFactory = new FrameworkElementFactory(typeof(Grid));

            var c0 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c0.SetValue(ColumnDefinition.WidthProperty, new GridLength(38));
            var c1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            var c2 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c2.SetValue(ColumnDefinition.WidthProperty, new GridLength(145));
            var c3 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c3.SetValue(ColumnDefinition.WidthProperty, new GridLength(85));
            var c4 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c4.SetValue(ColumnDefinition.WidthProperty, new GridLength(120));

            gridFactory.AppendChild(c0);
            gridFactory.AppendChild(c1);
            gridFactory.AppendChild(c2);
            gridFactory.AppendChild(c3);
            gridFactory.AppendChild(c4);

            // Checkbox
            var cbFactory = new FrameworkElementFactory(typeof(CheckBox));
            cbFactory.SetValue(CheckBox.TemplateProperty, CreateRedCheckBoxTemplate());
            cbFactory.SetValue(CheckBox.VerticalAlignmentProperty, VerticalAlignment.Center);
            cbFactory.SetValue(CheckBox.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            cbFactory.SetValue(CheckBox.CursorProperty, Cursors.Hand);
            cbFactory.SetBinding(CheckBox.IsCheckedProperty, new Binding("IsSelected") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            cbFactory.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(RowCheckBox_Click));
            cbFactory.SetValue(Grid.ColumnProperty, 0);
            gridFactory.AppendChild(cbFactory);

            // Item Name
            var nameFactory = new FrameworkElementFactory(typeof(TextBlock));
            nameFactory.SetBinding(TextBlock.TextProperty, new Binding("Name"));
            nameFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            nameFactory.SetValue(TextBlock.FontSizeProperty, 13.5);
            nameFactory.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2C2F36")));
            nameFactory.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            nameFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            nameFactory.SetValue(TextBlock.MarginProperty, new Thickness(0, 0, 10, 0));
            nameFactory.SetValue(Grid.ColumnProperty, 1);
            gridFactory.AppendChild(nameFactory);

            // Online Ver.
            var verFactory = new FrameworkElementFactory(typeof(TextBlock));
            verFactory.SetBinding(TextBlock.TextProperty, new Binding("OnlineVersion"));
            verFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            verFactory.SetValue(TextBlock.FontSizeProperty, 13.5);
            verFactory.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2C2F36")));
            verFactory.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            verFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            verFactory.SetValue(Grid.ColumnProperty, 2);
            gridFactory.AppendChild(verFactory);

            // Size
            var sizeFactory = new FrameworkElementFactory(typeof(TextBlock));
            sizeFactory.SetBinding(TextBlock.TextProperty, new Binding("SizeText"));
            sizeFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            sizeFactory.SetValue(TextBlock.FontSizeProperty, 13.5);
            sizeFactory.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2C2F36")));
            sizeFactory.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            sizeFactory.SetValue(Grid.ColumnProperty, 3);
            gridFactory.AppendChild(sizeFactory);

            // Status (clickable to open driver page if web)
            var statusFactory = new FrameworkElementFactory(typeof(TextBlock));
            statusFactory.SetBinding(TextBlock.TextProperty, new Binding("Status"));
            statusFactory.SetBinding(TextBlock.ForegroundProperty, new Binding("StatusBrush"));
            statusFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            statusFactory.SetValue(TextBlock.FontSizeProperty, 13.5);
            statusFactory.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            statusFactory.SetValue(TextBlock.CursorProperty, Cursors.Hand);
            statusFactory.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(StatusText_Click));
            statusFactory.SetValue(Grid.ColumnProperty, 4);
            gridFactory.AppendChild(statusFactory);

            borderFactory.AppendChild(gridFactory);
            template.VisualTree = borderFactory;
            return template;
        }

        private CheckBox CreateStyledCheckBox()
        {
            return new CheckBox
            {
                Template = CreateRedCheckBoxTemplate(),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
        }

        private ControlTemplate CreateRedCheckBoxTemplate()
        {
            var template = new ControlTemplate(typeof(CheckBox));

            var outer = new FrameworkElementFactory(typeof(Border), "OuterBox");
            outer.SetValue(Border.WidthProperty, 16.0);
            outer.SetValue(Border.HeightProperty, 16.0);
            outer.SetValue(Border.BorderThicknessProperty, new Thickness(1.5));
            outer.SetValue(Border.BorderBrushProperty, new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6A6E78")));
            outer.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            outer.SetValue(Border.CornerRadiusProperty, new CornerRadius(1));

            var inner = new FrameworkElementFactory(typeof(Rectangle), "InnerSquare");
            inner.SetValue(Rectangle.WidthProperty, 8.0);
            inner.SetValue(Rectangle.HeightProperty, 8.0);
            inner.SetValue(Rectangle.FillProperty, new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E51A2E")));
            inner.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);

            outer.AppendChild(inner);
            template.VisualTree = outer;

            var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E51A2E")), "OuterBox"));
            checkedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "InnerSquare"));
            template.Triggers.Add(checkedTrigger);

            return template;
        }

        private Button CreateHeaderIconButton(string text, double fontSize, string colorHex)
        {
            var btn = new Button
            {
                Content = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = fontSize,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex)),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Padding = new Thickness(6, 2, 6, 2)
            };

            var template = new ControlTemplate(typeof(Button));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            template.VisualTree = presenter;
            btn.Template = template;

            return btn;
        }

        private Button CreateGradientInstallButton()
        {
            var btn = new Button
            {
                Content = "Install",
                Width = 220,
                Height = 38,
                Foreground = Brushes.White,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(0)
            };

            var gradient = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };
            gradient.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#EF1B48"), 0.0));
            gradient.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#2853FF"), 1.0));

            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border), "BtnBorder");
            border.SetValue(Border.BackgroundProperty, gradient);
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);

            template.VisualTree = border;

            var disabledTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55, "BtnBorder"));
            template.Triggers.Add(disabledTrigger);

            btn.Template = template;
            return btn;
        }

        private async Task RunScanAsync()
        {
            _isBusy = true;
            _rescanBtn.IsEnabled = false;
            _installBtn.IsEnabled = false;
            _subTitleText.Text = "Scanning PC hardware...";
            _footerStatusText.Text = "Scanning devices...";
            _items.Clear();

            try
            {
                _summary = await Task.Run(() => HardwareScanner.GetSystemSummary());
                _brandText.Text = string.IsNullOrWhiteSpace(_summary.SystemBrand) ? "DRIVER UTILITY" : _summary.SystemBrand.ToLowerInvariant();
                _subTitleText.Text = string.Format("{0} • {1} • Checking Windows Update for latest drivers...",
                    _summary.MotherboardModel, _summary.OsName);

                var scanned = await Task.Run(() => HardwareScanner.ScanHardwareDrivers(_summary));
                foreach (var item in scanned)
                {
                    _items.Add(item);
                }
                UpdateSelectAllState();
                _footerStatusText.Text = string.Format("{0} hardware drivers detected • Checking online updates...", _items.Count);

                var wuUpdates = await WindowsUpdateChecker.SearchDriverUpdatesAsync();
                WindowsUpdateChecker.MergeUpdatesIntoList(_items, wuUpdates);
                UpdateSelectAllState();

                int pendingCount = _items.Count(x => x.HasWindowsUpdate || x.IsMissingDriver || x.Status == "Check Update");
                _subTitleText.Text = string.Format("{0} • {1} • Hover any row for Hardware ID & details",
                    _summary.MotherboardModel, _summary.OsName);
                _footerStatusText.Text = pendingCount > 0
                    ? string.Format("{0} items • {1} driver update(s) recommended", _items.Count, pendingCount)
                    : string.Format("{0} items • Select any driver to update or open vendor page", _items.Count);
            }
            catch (Exception ex)
            {
                _subTitleText.Text = "Scan warning: " + ex.Message;
                _footerStatusText.Text = "Scan completed with warnings.";
            }
            finally
            {
                _isBusy = false;
                _rescanBtn.IsEnabled = true;
                _installBtn.IsEnabled = true;
            }
        }

        private async Task InstallSelectedAsync()
        {
            if (_isBusy) return;

            var selected = _items.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Please select at least one hardware driver to install or update.",
                    "No Drivers Selected", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _isBusy = true;
            _rescanBtn.IsEnabled = false;
            _installBtn.IsEnabled = false;
            _installBtn.Content = "Installing...";

            var openedUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in selected)
            {
                if (item.HasWindowsUpdate && item.WindowsUpdateObject != null)
                {
                    item.Status = "Downloading...";
                    item.StatusBrush = HardwareScanner.BlueStatusBrush;
                    _footerStatusText.Text = "Downloading " + item.Name + "...";

                    bool ok = await WindowsUpdateChecker.DownloadAndInstallAsync(item, status =>
                    {
                        Dispatcher.Invoke(() =>
                        {
                            item.Status = status;
                            _footerStatusText.Text = status + " " + item.Name;
                        });
                    });

                    if (ok)
                    {
                        item.Status = "Installed";
                        item.StatusBrush = HardwareScanner.GreenStatusBrush;
                        item.IsSelected = false;
                        item.HasWindowsUpdate = false;
                    }
                    else
                    {
                        item.Status = "Run as Admin";
                        item.StatusBrush = HardwareScanner.RedStatusBrush;
                    }
                }
                else if (!string.IsNullOrWhiteSpace(item.DownloadUrl))
                {
                    item.Status = "Opened Page";
                    item.StatusBrush = HardwareScanner.GreenStatusBrush;
                    if (!openedUrls.Contains(item.DownloadUrl))
                    {
                        openedUrls.Add(item.DownloadUrl);
                        try
                        {
                            Process.Start(new ProcessStartInfo(item.DownloadUrl) { UseShellExecute = true });
                        }
                        catch { }
                    }
                }
            }

            UpdateSelectAllState();
            _footerStatusText.Text = openedUrls.Count > 0
                ? string.Format("Opened {0} official driver download page(s).", openedUrls.Count)
                : "Finished processing selected drivers.";

            _installBtn.Content = "Install";
            _installBtn.IsEnabled = true;
            _rescanBtn.IsEnabled = true;
            _isBusy = false;
        }

        private void StatusText_Click(object sender, MouseButtonEventArgs e)
        {
            var tb = sender as TextBlock;
            if (tb == null) return;
            var item = tb.DataContext as DriverItem;
            if (item == null || string.IsNullOrWhiteSpace(item.DownloadUrl)) return;

            try
            {
                Process.Start(new ProcessStartInfo(item.DownloadUrl) { UseShellExecute = true });
            }
            catch { }
        }

        private void SelectAllBox_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingSelectAll) return;
            bool checkAll = _selectAllBox.IsChecked == true;
            foreach (var item in _items)
            {
                item.IsSelected = checkAll;
            }
        }

        private void RowCheckBox_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectAllState();
        }

        private void UpdateSelectAllState()
        {
            _isUpdatingSelectAll = true;
            _selectAllBox.IsChecked = _items.Count > 0 && _items.All(x => x.IsSelected);
            _isUpdatingSelectAll = false;
        }
    }

    public class Program
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                var app = new Application();
                app.DispatcherUnhandledException += (s, e) =>
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "DriverUtility_error.log"),
                        e.Exception.ToString());
                    MessageBox.Show(e.Exception.ToString(), "DriverUtility Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    e.Handled = true;
                };
                app.Run(new MainWindow());
            }
            catch (Exception ex)
            {
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(System.IO.Path.GetTempPath(), "DriverUtility_error.log"),
                    ex.ToString());
                MessageBox.Show(ex.ToString(), "DriverUtility Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
