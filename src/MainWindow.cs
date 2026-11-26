using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Security.Principal;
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
        private static readonly Brush AccentBlue = FreezeBrush("#2563EB");
        private static readonly Brush TextPrimary = FreezeBrush("#0F172A");
        private static readonly Brush TextSecondary = FreezeBrush("#64748B");
        private static readonly Brush BorderSubtle = FreezeBrush("#E2E8F0");
        private static readonly Brush RowDivider = FreezeBrush("#F1F5F9");
        private static readonly Brush SurfaceWhite = FreezeBrush("#FFFFFF");
        private static readonly Brush SurfaceMuted = FreezeBrush("#F8FAFC");

        private static readonly Brush PillBlueBg = FreezeBrush("#EFF6FF");
        private static readonly Brush PillBlueFg = FreezeBrush("#2563EB");
        private static readonly Brush PillGreenBg = FreezeBrush("#F0FDF4");
        private static readonly Brush PillGreenFg = FreezeBrush("#16A34A");
        private static readonly Brush PillRedBg = FreezeBrush("#FEF2F2");
        private static readonly Brush PillRedFg = FreezeBrush("#DC2626");
        private static readonly Brush PillGrayBg = FreezeBrush("#F1F5F9");
        private static readonly Brush PillGrayFg = FreezeBrush("#475569");

        private ObservableCollection<DriverItem> _items;
        private ObservableCollection<SpecGroup> _specGroups;
        private SystemSummary _summary;
        private TextBlock _brandText;
        private TextBlock _subTitleText;
        private TextBlock _footerStatusText;
        private CheckBox _selectAllBox;
        private TextBlock _selectAllLabel;
        private Button _updateBtn;
        private Button _copySpecsBtn;
        private Button _rescanBtn;
        private Button _adminBtn;
        private Button _driversTabBtn;
        private Button _specsTabBtn;
        private Border _colHeaderBorder;
        private ScrollViewer _driversScroll;
        private ScrollViewer _specsScroll;
        private ProgressBar _progressBar;
        private bool _isUpdatingSelectAll;
        private bool _isBusy;
        private bool _showingSpecs;

        public MainWindow()
        {
            Title = "DriverPulse";
            Width = 820;
            Height = 620;
            MinWidth = 680;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            ShowInTaskbar = true;

            _items = new ObservableCollection<DriverItem>();
            _specGroups = new ObservableCollection<SpecGroup>();
            BuildUi();

            Loaded += async (s, e) => await RunScanAsync();
        }

        private static Brush FreezeBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        private static bool IsRunningAsAdmin()
        {
            try
            {
                using (var id = WindowsIdentity.GetCurrent())
                {
                    var principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        private void BuildUi()
        {
            var outerBorder = new Border
            {
                Background = SurfaceWhite,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(10),
                ClipToBounds = true,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    Direction = 270,
                    ShadowDepth = 4,
                    BlurRadius = 18,
                    Opacity = 0.12
                }
            };

            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(76) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(68) });

            // 1. Minimalist Header
            var headerBorder = new Border
            {
                Background = SurfaceWhite,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(24, 0, 20, 0)
            };
            headerBorder.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ChangedButton == MouseButton.Left) DragMove();
            };

            var headerGrid = new Grid();
            var titleStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Orientation = Orientation.Vertical
            };

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var accentDot = new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = AccentBlue,
                Margin = new Thickness(0, 1, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            _brandText = new TextBlock
            {
                Text = "DriverPulse",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };

            titleRow.Children.Add(accentDot);
            titleRow.Children.Add(_brandText);

            _subTitleText = new TextBlock
            {
                Text = "Scanning PC hardware & Windows Update...",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                Foreground = TextSecondary,
                Margin = new Thickness(20, 3, 0, 0)
            };

            titleStack.Children.Add(titleRow);
            titleStack.Children.Add(_subTitleText);
            headerGrid.Children.Add(titleStack);

            var headerControls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            // Segmented tab switcher: Drivers | PC Specs
            var tabBar = new Border
            {
                Background = PillGrayBg,
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var tabStack = new StackPanel { Orientation = Orientation.Horizontal };
            _driversTabBtn = CreatePillButton("Drivers", SurfaceWhite, TextPrimary);
            _driversTabBtn.Margin = new Thickness(0, 0, 2, 0);
            _driversTabBtn.Click += (s, e) => SwitchTab(false);

            _specsTabBtn = CreatePillButton("PC Specs", Brushes.Transparent, TextSecondary);
            _specsTabBtn.Click += (s, e) => SwitchTab(true);

            tabStack.Children.Add(_driversTabBtn);
            tabStack.Children.Add(_specsTabBtn);
            tabBar.Child = tabStack;
            headerControls.Children.Add(tabBar);

            bool isAdmin = IsRunningAsAdmin();
            _adminBtn = CreatePillButton(
                isAdmin ? "Admin" : "Run as Admin",
                isAdmin ? PillGreenBg : PillGrayBg,
                isAdmin ? PillGreenFg : PillGrayFg);
            _adminBtn.Margin = new Thickness(0, 0, 8, 0);
            _adminBtn.IsEnabled = !isAdmin;
            _adminBtn.ToolTip = isAdmin
                ? "Running with Administrator privileges for direct driver installs"
                : "Click to restart as Administrator for direct driver installation";
            _adminBtn.Click += (s, e) => RelaunchAsAdmin();

            _rescanBtn = CreatePillButton("Rescan", SurfaceMuted, TextPrimary, BorderSubtle);
            _rescanBtn.Margin = new Thickness(0, 0, 12, 0);
            _rescanBtn.Click += async (s, e) =>
            {
                if (!_isBusy) await RunScanAsync();
            };

            var minBtn = CreateWindowGlyphButton("—", 13);
            minBtn.Margin = new Thickness(0, 0, 4, 0);
            minBtn.Click += (s, e) => WindowState = WindowState.Minimized;

            var closeBtn = CreateWindowGlyphButton("✕", 14);
            closeBtn.Click += (s, e) => Close();

            headerControls.Children.Add(_adminBtn);
            headerControls.Children.Add(_rescanBtn);
            headerControls.Children.Add(minBtn);
            headerControls.Children.Add(closeBtn);
            headerGrid.Children.Add(headerControls);

            headerBorder.Child = headerGrid;
            Grid.SetRow(headerBorder, 0);
            rootGrid.Children.Add(headerBorder);

            // 2. Column Header Bar
            _colHeaderBorder = new Border
            {
                Background = SurfaceMuted,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(24, 0, 28, 0)
            };
            var colHeaderGrid = CreateRowColumnsGrid();
            colHeaderGrid.Children.Add(CreateColHeader("HARDWARE / DRIVER", 1));
            colHeaderGrid.Children.Add(CreateColHeader("INSTALLED", 2));
            colHeaderGrid.Children.Add(CreateColHeader("AVAILABLE", 3));
            colHeaderGrid.Children.Add(CreateColHeader("SIZE", 4));
            colHeaderGrid.Children.Add(CreateColHeader("STATUS", 5));

            _colHeaderBorder.Child = colHeaderGrid;
            Grid.SetRow(_colHeaderBorder, 1);
            rootGrid.Children.Add(_colHeaderBorder);

            // 3. Scrollable Drivers List
            _driversScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Background = SurfaceWhite,
                Padding = new Thickness(24, 4, 20, 4)
            };

            var itemsControl = new ItemsControl
            {
                ItemsSource = _items,
                ItemTemplate = CreateDriverRowTemplate()
            };

            _driversScroll.Content = itemsControl;
            Grid.SetRow(_driversScroll, 2);
            rootGrid.Children.Add(_driversScroll);

            // 3b. Scrollable PC Specs View (hidden initially)
            _specsScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Background = SurfaceMuted,
                Padding = new Thickness(24, 16, 20, 16),
                Visibility = Visibility.Collapsed
            };
            var specsControl = new ItemsControl
            {
                ItemsSource = _specGroups,
                ItemTemplate = CreateSpecGroupTemplate()
            };
            _specsScroll.Content = specsControl;
            Grid.SetRow(_specsScroll, 1);
            Grid.SetRowSpan(_specsScroll, 2);
            rootGrid.Children.Add(_specsScroll);

            // 4. Thin Progress Bar
            _progressBar = new ProgressBar
            {
                Height = 3,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                BorderThickness = new Thickness(0),
                Background = RowDivider,
                Foreground = AccentBlue,
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_progressBar, 3);
            rootGrid.Children.Add(_progressBar);

            // 5. Clean Minimalist Footer
            var footerBorder = new Border
            {
                Background = SurfaceMuted,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(24, 0, 24, 0)
            };
            var footerGrid = new Grid();

            var leftFooter = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };

            _selectAllBox = new CheckBox
            {
                Template = CreateModernCheckBoxTemplate(),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            _selectAllBox.Click += SelectAllBox_Click;

            _selectAllLabel = new TextBlock
            {
                Text = "Select All",
                Foreground = TextPrimary,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 16, 0),
                Cursor = Cursors.Hand
            };
            _selectAllLabel.MouseLeftButtonDown += (s, e) =>
            {
                _selectAllBox.IsChecked = !(_selectAllBox.IsChecked == true);
                SelectAllBox_Click(_selectAllBox, null);
            };

            _footerStatusText = new TextBlock
            {
                Text = "",
                Foreground = TextSecondary,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center
            };

            leftFooter.Children.Add(_selectAllBox);
            leftFooter.Children.Add(_selectAllLabel);
            leftFooter.Children.Add(_footerStatusText);

            _updateBtn = CreatePrimaryActionButton("Update Drivers");
            _updateBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _updateBtn.VerticalAlignment = VerticalAlignment.Center;
            _updateBtn.Click += async (s, e) => await UpdateSelectedAsync();

            _copySpecsBtn = CreatePrimaryActionButton("Copy Specs");
            _copySpecsBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _copySpecsBtn.VerticalAlignment = VerticalAlignment.Center;
            _copySpecsBtn.Visibility = Visibility.Collapsed;
            _copySpecsBtn.Click += CopySpecsBtn_Click;

            footerGrid.Children.Add(leftFooter);
            footerGrid.Children.Add(_updateBtn);
            footerGrid.Children.Add(_copySpecsBtn);

            footerBorder.Child = footerGrid;
            Grid.SetRow(footerBorder, 4);
            rootGrid.Children.Add(footerBorder);

            outerBorder.Child = rootGrid;
            Content = outerBorder;
        }

        private Grid CreateRowColumnsGrid()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
            return g;
        }

        private TextBlock CreateColHeader(string text, int col)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tb, col);
            return tb;
        }

        private DataTemplate CreateDriverRowTemplate()
        {
            var template = new DataTemplate(typeof(DriverItem));

            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.MinHeightProperty, 48.0);
            borderFactory.SetValue(Border.BorderBrushProperty, RowDivider);
            borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
            borderFactory.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            borderFactory.SetBinding(Border.ToolTipProperty, new Binding("DetailTooltip"));

            var gridFactory = new FrameworkElementFactory(typeof(Grid));

            var c0 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c0.SetValue(ColumnDefinition.WidthProperty, new GridLength(34));
            var c1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            var c2 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c2.SetValue(ColumnDefinition.WidthProperty, new GridLength(110));
            var c3 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c3.SetValue(ColumnDefinition.WidthProperty, new GridLength(110));
            var c4 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c4.SetValue(ColumnDefinition.WidthProperty, new GridLength(72));
            var c5 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c5.SetValue(ColumnDefinition.WidthProperty, new GridLength(136));

            gridFactory.AppendChild(c0);
            gridFactory.AppendChild(c1);
            gridFactory.AppendChild(c2);
            gridFactory.AppendChild(c3);
            gridFactory.AppendChild(c4);
            gridFactory.AppendChild(c5);

            // Checkbox
            var cbFactory = new FrameworkElementFactory(typeof(CheckBox));
            cbFactory.SetValue(CheckBox.TemplateProperty, CreateModernCheckBoxTemplate());
            cbFactory.SetValue(CheckBox.VerticalAlignmentProperty, VerticalAlignment.Center);
            cbFactory.SetValue(CheckBox.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            cbFactory.SetValue(CheckBox.CursorProperty, Cursors.Hand);
            cbFactory.SetBinding(CheckBox.IsCheckedProperty, new Binding("IsSelected") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            cbFactory.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(RowCheckBox_Click));
            cbFactory.SetValue(Grid.ColumnProperty, 0);
            gridFactory.AppendChild(cbFactory);

            // Item Name + Category subtitle
            var nameStack = new FrameworkElementFactory(typeof(StackPanel));
            nameStack.SetValue(StackPanel.VerticalAlignmentProperty, VerticalAlignment.Center);
            nameStack.SetValue(StackPanel.MarginProperty, new Thickness(0, 6, 12, 6));
            nameStack.SetValue(Grid.ColumnProperty, 1);

            var nameFactory = new FrameworkElementFactory(typeof(TextBlock));
            nameFactory.SetBinding(TextBlock.TextProperty, new Binding("Name"));
            nameFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            nameFactory.SetValue(TextBlock.FontSizeProperty, 13.0);
            nameFactory.SetValue(TextBlock.FontWeightProperty, FontWeights.Medium);
            nameFactory.SetValue(TextBlock.ForegroundProperty, TextPrimary);
            nameFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

            var catFactory = new FrameworkElementFactory(typeof(TextBlock));
            catFactory.SetBinding(TextBlock.TextProperty, new Binding("Category"));
            catFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            catFactory.SetValue(TextBlock.FontSizeProperty, 11.0);
            catFactory.SetValue(TextBlock.ForegroundProperty, TextSecondary);

            nameStack.AppendChild(nameFactory);
            nameStack.AppendChild(catFactory);
            gridFactory.AppendChild(nameStack);

            // Installed Ver.
            var instFactory = new FrameworkElementFactory(typeof(TextBlock));
            instFactory.SetBinding(TextBlock.TextProperty, new Binding("InstalledVersion"));
            instFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            instFactory.SetValue(TextBlock.FontSizeProperty, 12.0);
            instFactory.SetValue(TextBlock.ForegroundProperty, TextSecondary);
            instFactory.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            instFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            instFactory.SetValue(Grid.ColumnProperty, 2);
            gridFactory.AppendChild(instFactory);

            // Available / Online Ver.
            var verFactory = new FrameworkElementFactory(typeof(TextBlock));
            verFactory.SetBinding(TextBlock.TextProperty, new Binding("OnlineVersion"));
            verFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            verFactory.SetValue(TextBlock.FontSizeProperty, 12.0);
            verFactory.SetValue(TextBlock.ForegroundProperty, TextPrimary);
            verFactory.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            verFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            verFactory.SetValue(Grid.ColumnProperty, 3);
            gridFactory.AppendChild(verFactory);

            // Size
            var sizeFactory = new FrameworkElementFactory(typeof(TextBlock));
            sizeFactory.SetBinding(TextBlock.TextProperty, new Binding("SizeText"));
            sizeFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            sizeFactory.SetValue(TextBlock.FontSizeProperty, 12.0);
            sizeFactory.SetValue(TextBlock.ForegroundProperty, TextSecondary);
            sizeFactory.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            sizeFactory.SetValue(Grid.ColumnProperty, 4);
            gridFactory.AppendChild(sizeFactory);

            // Status Pill Badge
            var pillFactory = new FrameworkElementFactory(typeof(Border));
            pillFactory.SetBinding(Border.BackgroundProperty, new Binding("StatusBackground"));
            pillFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            pillFactory.SetValue(Border.PaddingProperty, new Thickness(10, 4, 10, 4));
            pillFactory.SetValue(Border.VerticalAlignmentProperty, VerticalAlignment.Center);
            pillFactory.SetValue(Border.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            pillFactory.SetValue(Grid.ColumnProperty, 5);

            var statusFactory = new FrameworkElementFactory(typeof(TextBlock));
            statusFactory.SetBinding(TextBlock.TextProperty, new Binding("Status"));
            statusFactory.SetBinding(TextBlock.ForegroundProperty, new Binding("StatusBrush"));
            statusFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            statusFactory.SetValue(TextBlock.FontSizeProperty, 11.5);
            statusFactory.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);

            pillFactory.AppendChild(statusFactory);
            gridFactory.AppendChild(pillFactory);

            borderFactory.AppendChild(gridFactory);
            template.VisualTree = borderFactory;
            return template;
        }

        private DataTemplate CreateSpecGroupTemplate()
        {
            var groupTemplate = new DataTemplate(typeof(SpecGroup));

            var cardFactory = new FrameworkElementFactory(typeof(Border));
            cardFactory.SetValue(Border.BackgroundProperty, SurfaceWhite);
            cardFactory.SetValue(Border.BorderBrushProperty, BorderSubtle);
            cardFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cardFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            cardFactory.SetValue(Border.PaddingProperty, new Thickness(16, 12, 16, 12));
            cardFactory.SetValue(Border.MarginProperty, new Thickness(0, 0, 0, 12));

            var stack = new FrameworkElementFactory(typeof(StackPanel));

            var titleTb = new FrameworkElementFactory(typeof(TextBlock));
            titleTb.SetBinding(TextBlock.TextProperty, new Binding("Title"));
            titleTb.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            titleTb.SetValue(TextBlock.FontSizeProperty, 13.0);
            titleTb.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            titleTb.SetValue(TextBlock.ForegroundProperty, AccentBlue);
            titleTb.SetValue(TextBlock.MarginProperty, new Thickness(0, 0, 0, 8));
            stack.AppendChild(titleTb);

            var itemsList = new FrameworkElementFactory(typeof(ItemsControl));
            itemsList.SetBinding(ItemsControl.ItemsSourceProperty, new Binding("Items"));

            var itemTemplate = new DataTemplate(typeof(SpecItem));
            var rowGrid = new FrameworkElementFactory(typeof(Grid));
            rowGrid.SetValue(Grid.MarginProperty, new Thickness(0, 3, 0, 3));

            var c0 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c0.SetValue(ColumnDefinition.WidthProperty, new GridLength(145));
            var c1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            rowGrid.AppendChild(c0);
            rowGrid.AppendChild(c1);

            var lbl = new FrameworkElementFactory(typeof(TextBlock));
            lbl.SetBinding(TextBlock.TextProperty, new Binding("Label"));
            lbl.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            lbl.SetValue(TextBlock.FontSizeProperty, 12.0);
            lbl.SetValue(TextBlock.ForegroundProperty, TextSecondary);
            lbl.SetValue(Grid.ColumnProperty, 0);

            var val = new FrameworkElementFactory(typeof(TextBlock));
            val.SetBinding(TextBlock.TextProperty, new Binding("Value"));
            val.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe UI"));
            val.SetValue(TextBlock.FontSizeProperty, 12.5);
            val.SetValue(TextBlock.FontWeightProperty, FontWeights.Medium);
            val.SetValue(TextBlock.ForegroundProperty, TextPrimary);
            val.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            val.SetValue(Grid.ColumnProperty, 1);

            rowGrid.AppendChild(lbl);
            rowGrid.AppendChild(val);
            itemTemplate.VisualTree = rowGrid;

            itemsList.SetValue(ItemsControl.ItemTemplateProperty, itemTemplate);
            stack.AppendChild(itemsList);
            cardFactory.AppendChild(stack);
            groupTemplate.VisualTree = cardFactory;
            return groupTemplate;
        }

        private void SwitchTab(bool showSpecs)
        {
            _showingSpecs = showSpecs;

            _colHeaderBorder.Visibility = showSpecs ? Visibility.Collapsed : Visibility.Visible;
            _driversScroll.Visibility = showSpecs ? Visibility.Collapsed : Visibility.Visible;
            _specsScroll.Visibility = showSpecs ? Visibility.Visible : Visibility.Collapsed;

            _selectAllBox.Visibility = showSpecs ? Visibility.Collapsed : Visibility.Visible;
            _selectAllLabel.Visibility = showSpecs ? Visibility.Collapsed : Visibility.Visible;
            _updateBtn.Visibility = showSpecs ? Visibility.Collapsed : Visibility.Visible;
            _copySpecsBtn.Visibility = showSpecs ? Visibility.Visible : Visibility.Collapsed;

            UpdatePillButtonVisual(_driversTabBtn, !showSpecs ? SurfaceWhite : Brushes.Transparent, !showSpecs ? TextPrimary : TextSecondary);
            UpdatePillButtonVisual(_specsTabBtn, showSpecs ? SurfaceWhite : Brushes.Transparent, showSpecs ? TextPrimary : TextSecondary);

            if (showSpecs)
            {
                _footerStatusText.Text = string.Format("{0} hardware categories", _specGroups.Count);
            }
        }

        private void UpdatePillButtonVisual(Button btn, Brush bg, Brush fg)
        {
            btn.Foreground = fg;
            btn.ApplyTemplate();
            var bdr = btn.Template.FindName("PillBorder", btn) as Border;
            if (bdr != null) bdr.Background = bg;
        }

        private void CopySpecsBtn_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("DriverPulse - PC Hardware Specs");
                sb.AppendLine(new string('=', 40));
                foreach (var g in _specGroups)
                {
                    sb.AppendLine();
                    sb.AppendLine("[" + g.Title + "]");
                    foreach (var it in g.Items)
                    {
                        sb.AppendLine(string.Format("{0}: {1}", it.Label, it.Value));
                    }
                }
                Clipboard.SetText(sb.ToString());
                _footerStatusText.Text = "PC specs copied to clipboard.";
            }
            catch { }
        }

        private ControlTemplate CreateModernCheckBoxTemplate()
        {
            var template = new ControlTemplate(typeof(CheckBox));

            var outer = new FrameworkElementFactory(typeof(Border), "OuterBox");
            outer.SetValue(Border.WidthProperty, 17.0);
            outer.SetValue(Border.HeightProperty, 17.0);
            outer.SetValue(Border.BorderThicknessProperty, new Thickness(1.5));
            outer.SetValue(Border.BorderBrushProperty, FreezeBrush("#CBD5E1"));
            outer.SetValue(Border.BackgroundProperty, SurfaceWhite);
            outer.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));

            var checkPath = new FrameworkElementFactory(typeof(Path), "CheckGlyph");
            checkPath.SetValue(Path.DataProperty, Geometry.Parse("M 3.5,8.5 L 6.8,11.8 L 13,5"));
            checkPath.SetValue(Path.StrokeProperty, SurfaceWhite);
            checkPath.SetValue(Path.StrokeThicknessProperty, 2.0);
            checkPath.SetValue(Path.StrokeStartLineCapProperty, PenLineCap.Round);
            checkPath.SetValue(Path.StrokeEndLineCapProperty, PenLineCap.Round);
            checkPath.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);

            outer.AppendChild(checkPath);
            template.VisualTree = outer;

            var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, AccentBlue, "OuterBox"));
            checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, AccentBlue, "OuterBox"));
            checkedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "CheckGlyph"));
            template.Triggers.Add(checkedTrigger);

            return template;
        }

        private Button CreatePillButton(string text, Brush bg, Brush fg, Brush border = null)
        {
            var btn = new Button
            {
                Content = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = fg,
                Background = bg,
                BorderBrush = border ?? Brushes.Transparent,
                BorderThickness = new Thickness(border != null ? 1 : 0),
                Padding = new Thickness(12, 6, 12, 6),
                Cursor = Cursors.Hand
            };

            var template = new ControlTemplate(typeof(Button));
            var bdr = new FrameworkElementFactory(typeof(Border), "PillBorder");
            bdr.SetValue(Border.BackgroundProperty, bg);
            bdr.SetValue(Border.BorderBrushProperty, border ?? Brushes.Transparent);
            bdr.SetValue(Border.BorderThicknessProperty, new Thickness(border != null ? 1 : 0));
            bdr.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bdr.SetValue(Border.PaddingProperty, new Thickness(12, 5, 12, 5));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bdr.AppendChild(cp);

            template.VisualTree = bdr;
            btn.Template = template;
            return btn;
        }

        private Button CreateWindowGlyphButton(string glyph, double fontSize)
        {
            var btn = new Button
            {
                Content = glyph,
                Width = 30,
                Height = 30,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = fontSize,
                Foreground = TextSecondary,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };

            var template = new ControlTemplate(typeof(Button));
            var bdr = new FrameworkElementFactory(typeof(Border), "GlyphBg");
            bdr.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bdr.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bdr.AppendChild(cp);

            template.VisualTree = bdr;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, PillGrayBg, "GlyphBg"));
            template.Triggers.Add(hover);

            btn.Template = template;
            return btn;
        }

        private Button CreatePrimaryActionButton(string text)
        {
            var btn = new Button
            {
                Content = text,
                Width = 170,
                Height = 38,
                Foreground = SurfaceWhite,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(0)
            };

            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border), "BtnBorder");
            border.SetValue(Border.BackgroundProperty, AccentBlue);
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);

            template.VisualTree = border;

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, FreezeBrush("#1D4ED8"), "BtnBorder"));
            template.Triggers.Add(hoverTrigger);

            var disabledTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55, "BtnBorder"));
            template.Triggers.Add(disabledTrigger);

            btn.Template = template;
            return btn;
        }

        private void ApplyStatusVisuals(DriverItem item)
        {
            if (item.HasWindowsUpdate)
            {
                item.StatusBrush = PillBlueFg;
                item.StatusBackground = PillBlueBg;
            }
            else if (item.IsMissingDriver)
            {
                item.Status = "Missing Driver";
                item.StatusBrush = PillRedFg;
                item.StatusBackground = PillRedBg;
            }
            else if (item.Status == "Check Update")
            {
                item.Status = "Outdated";
                item.StatusBrush = PillRedFg;
                item.StatusBackground = PillRedBg;
            }
            else
            {
                item.Status = "Up to date";
                item.StatusBrush = PillGreenFg;
                item.StatusBackground = PillGreenBg;
            }
        }

        private async Task RunScanAsync()
        {
            _isBusy = true;
            _rescanBtn.IsEnabled = false;
            _updateBtn.IsEnabled = false;
            _progressBar.Visibility = Visibility.Visible;
            _progressBar.IsIndeterminate = true;
            _subTitleText.Text = "Scanning PC hardware...";
            _footerStatusText.Text = "Scanning devices...";
            _items.Clear();
            _specGroups.Clear();

            try
            {
                _summary = await Task.Run(() => HardwareScanner.GetSystemSummary());
                _brandText.Text = "DriverPulse";
                _subTitleText.Text = string.Format("{0} {1} • {2} • Checking Windows Update...",
                    _summary.SystemBrand, _summary.MotherboardModel, _summary.OsName);

                var specsTask = Task.Run(() => HardwareScanner.GetFullPcSpecs());
                var scannedTask = Task.Run(() => HardwareScanner.ScanHardwareDrivers(_summary));
                await Task.WhenAll(specsTask, scannedTask);

                foreach (var g in specsTask.Result)
                {
                    _specGroups.Add(g);
                }

                var scanned = scannedTask.Result;
                foreach (var item in scanned)
                {
                    item.SizeText = "--";
                    ApplyStatusVisuals(item);
                    _items.Add(item);
                }
                UpdateSelectAllState();
                _footerStatusText.Text = string.Format("{0} devices detected • Querying online updates...", _items.Count);

                var wuUpdates = await WindowsUpdateChecker.SearchDriverUpdatesAsync();
                WindowsUpdateChecker.MergeUpdatesIntoList(_items, wuUpdates);
                foreach (var item in _items)
                {
                    ApplyStatusVisuals(item);
                }
                UpdateSelectAllState();

                int wuCount = _items.Count(x => x.HasWindowsUpdate);
                int missingCount = _items.Count(x => x.IsMissingDriver);
                _subTitleText.Text = string.Format("{0} {1} • {2} • BIOS {3}",
                    _summary.SystemBrand, _summary.MotherboardModel, _summary.OsName, _summary.BiosVersion);

                if (wuCount > 0)
                {
                    _footerStatusText.Text = string.Format("{0} update(s) ready to download & install", wuCount);
                }
                else if (missingCount > 0)
                {
                    _footerStatusText.Text = string.Format("{0} device(s) missing drivers", missingCount);
                }
                else
                {
                    _footerStatusText.Text = string.Format("{0} hardware drivers scanned • All Windows Update drivers current", _items.Count);
                }
            }
            catch (Exception ex)
            {
                _subTitleText.Text = "Scan warning: " + ex.Message;
                _footerStatusText.Text = "Scan completed with warnings.";
            }
            finally
            {
                _progressBar.IsIndeterminate = false;
                _progressBar.Visibility = Visibility.Collapsed;
                _isBusy = false;
                _rescanBtn.IsEnabled = true;
                _updateBtn.IsEnabled = true;
            }
        }

        private async Task UpdateSelectedAsync()
        {
            if (_isBusy) return;

            var selected = _items.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Select at least one driver to update.",
                    "DriverPulse", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!IsRunningAsAdmin())
            {
                var res = MessageBox.Show(
                    "Installing drivers on Windows requires Administrator privileges.\n\nRestart DriverPulse as Administrator now?",
                    "Administrator Permission Required",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (res == MessageBoxResult.Yes)
                {
                    RelaunchAsAdmin();
                }
                return;
            }

            _isBusy = true;
            _rescanBtn.IsEnabled = false;
            _updateBtn.IsEnabled = false;
            _updateBtn.Content = "Updating...";
            _progressBar.Visibility = Visibility.Visible;
            _progressBar.IsIndeterminate = false;
            _progressBar.Maximum = selected.Count;
            _progressBar.Value = 0;

            int installedCount = 0;
            int upToDateCount = 0;

            // Refresh PnP device scan first
            await Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo("pnputil.exe", "/scan-devices")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    var p = Process.Start(psi);
                    if (p != null) p.WaitForExit(10000);
                }
                catch { }
            });

            // Re-check Windows Update online for any selected items that don't yet have a package attached
            if (selected.Any(x => !x.HasWindowsUpdate))
            {
                _footerStatusText.Text = "Checking Windows Update servers for selected drivers...";
                var freshUpdates = await WindowsUpdateChecker.SearchDriverUpdatesAsync();
                WindowsUpdateChecker.MergeUpdatesIntoList(_items, freshUpdates);
            }

            foreach (var item in selected)
            {
                if (item.HasWindowsUpdate && item.WindowsUpdateObject != null)
                {
                    item.Status = "Downloading...";
                    item.StatusBrush = PillBlueFg;
                    item.StatusBackground = PillBlueBg;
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
                        item.Status = "Updated";
                        item.StatusBrush = PillGreenFg;
                        item.StatusBackground = PillGreenBg;
                        item.IsSelected = false;
                        item.HasWindowsUpdate = false;
                        installedCount++;
                    }
                    else
                    {
                        item.Status = "Install Failed";
                        item.StatusBrush = PillRedFg;
                        item.StatusBackground = PillRedBg;
                    }
                }
                else
                {
                    // No newer driver package exists on Windows Update for this device
                    item.Status = "Up to date";
                    item.StatusBrush = PillGreenFg;
                    item.StatusBackground = PillGreenBg;
                    item.IsSelected = false;
                    upToDateCount++;
                }

                _progressBar.Value += 1;
            }

            UpdateSelectAllState();
            _footerStatusText.Text = string.Format(
                "Done: {0} driver(s) updated, {1} already up to date.",
                installedCount, upToDateCount);

            _progressBar.Visibility = Visibility.Collapsed;
            _updateBtn.Content = "Update Drivers";
            _updateBtn.IsEnabled = true;
            _rescanBtn.IsEnabled = true;
            _isBusy = false;
        }

        private void RelaunchAsAdmin()
        {
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                Process.Start(new ProcessStartInfo(exePath)
                {
                    UseShellExecute = true,
                    Verb = "runas"
                });
                Close();
            }
            catch
            {
                // User cancelled UAC prompt
            }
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
