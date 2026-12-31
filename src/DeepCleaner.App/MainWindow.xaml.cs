using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using DeepCleaner.App.ViewModels;

namespace DeepCleaner.App;

/// <summary>
/// النسخة المدمجة الأفضل: التصميم المعتمد (DeepCleaner-UI.html) حرفيًا
/// + منطق حقيقي (فحص/حجر/استعادة/حذف نهائي) + عداد إبرة ببيانات فعلية.
/// نافذة ويندوز بإطار نظامي داكن (إدارة النوافذ من ويندوز — كما في التصميم).
/// </summary>
public partial class MainWindow : Window
{
    private const string ToolUrl = "https://github.com/allmyprojects12/DDCleaner";

    private readonly MainViewModel _vm = new();
    private readonly List<Button> _driveButtons = [];
    private readonly ObservableCollection<string> _exclusions =
        ["D:\\Projects\\Thesis", "C:\\Family-Photos", "*.psd"];
    private ICollectionView? _catsView;
    private string _filter = "all";
    private bool _isDark = true;
    private bool _english;
    private bool _dirty;
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(2.6) };

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _vm.PropertyChanged += VmChanged;
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); ToastBar.Visibility = Visibility.Collapsed; };
        Loaded += (_, _) =>
        {
            ApplyDarkTitlebar(_isDark);
            _catsView = CollectionViewSource.GetDefaultView(_vm.Categories);
            _catsView.Filter = o => _filter == "all" || (o is CategoryItem c && c.SafetyKey == _filter);
            BuildDriveChips();
            ShowFirstDrive();
            UpdateLangButtons();
            RenderExclusions();
            UpdateQuarEmpty();
        };
    }

    private void VmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsIdle))
            ScanProgress.Visibility = _vm.IsIdle ? Visibility.Collapsed : Visibility.Visible;
        if (e.PropertyName == nameof(MainViewModel.QuarantineCount))
            UpdateQuarEmpty();
        if (e.PropertyName == nameof(MainViewModel.Drives))
            Dispatcher.Invoke(() => { BuildDriveChips(); ShowFirstDrive(); });
    }

    private void UpdateQuarEmpty() =>
        QuarEmptyText.Visibility = _vm.QuarantineCount == 0 ? Visibility.Visible : Visibility.Collapsed;

    /* ═══════ إطار النافذة الداكن (ويندوز 11) ═══════ */
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private void ApplyDarkTitlebar(bool dark)
    {
        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            int use = dark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20, ref use, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    /* ═══════ إشعار سفلي (Toast) — كالتصميم ═══════ */
    private void ShowToast(string text)
    {
        ToastText.Text = text;
        ToastBar.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    /* ═══════ عداد الإبرة — بيانات حقيقية ═══════ */
    private void BuildDriveChips()
    {
        DriveChipsPanel.Children.Clear();
        _driveButtons.Clear();
        foreach (var d in _vm.Drives)
        {
            var drive = d;
            var b = new Button
            {
                Content = $"{drive.Name} {drive.UsedPct}%",
                Margin = new Thickness(3, 0, 3, 0),
                Padding = new Thickness(11, 3, 11, 3),
                FontSize = 11,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = $"عرض استخدام القرص {drive.Name}"
            };
            b.SetResourceReference(StyleProperty, "FChip");
            b.Click += (_, _) => ShowDrive(drive);
            DriveChipsPanel.Children.Add(b);
            _driveButtons.Add(b);
        }
    }

    private void ShowFirstDrive()
    {
        if (_vm.Drives.Count > 0) ShowDrive(_vm.Drives[0]);
    }

    private void ShowDrive(DriveItem drive)
    {
        NeedleRotate.Angle = -90 + drive.UsedPct * 1.8;
        GaugePctText.Text = drive.UsedPct + "%";
        GaugeHintText.Text = $"{drive.Name} — {drive.FreeDisplay}";
        foreach (var b in _driveButtons)
            b.FontWeight = b.Content is string s && s.StartsWith(drive.Name, StringComparison.OrdinalIgnoreCase)
                ? FontWeights.Bold : FontWeights.Normal;
    }

    /* ═══════ الستايل داكن / فاتح ═══════ */
    private void ThemeClick(object sender, RoutedEventArgs e) => SetTheme(!_isDark, markDirty: true);

    private void SetTheme(bool dark, bool markDirty)
    {
        _isDark = dark;
        Set("BgBrush", dark ? "#070C18" : "#E8EEF7");
        Set("Bg2Brush", dark ? "#0B1224" : "#DDE7F3");
        Set("CardBrush", dark ? "#E016223A" : "#F2FFFFFF");
        Set("CardSolidBrush", dark ? "#16223A" : "#FFFFFF");
        Set("Card2Brush", dark ? "#1B2A45" : "#EEF3FA");
        Set("LineBrush", dark ? "#38466A" : "#C9D6E8");
        Set("TextBrush", dark ? "#EAF1FB" : "#0F1D33");
        Set("MutedBrush", dark ? "#8FA6C4" : "#54687F");
        BtnTheme.Content = dark ? "" : ""; // هلال / شمس
        BtnTheme.ToolTip = _english
            ? (dark ? "Switch to light style" : "Switch to dark style")
            : (dark ? "التبديل إلى الستايل الفاتح" : "التبديل إلى الستايل الداكن");
        if (IsInitialized)
        {
            ApplyDarkTitlebar(dark);
            ChkDark.Checked -= SettingChanged; ChkDark.Unchecked -= SettingChanged;
            ChkDark.IsChecked = dark;
            ChkDark.Checked += SettingChanged; ChkDark.Unchecked += SettingChanged;
        }
        if (markDirty) MarkDirty();
    }

    private void Set(string key, string hex) =>
        Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

    /* ═══════ AR | EN — يقلب اتجاه النافذة فينعكس النافبار تلقائيًا ═══════ */
    private void LangArClick(object sender, RoutedEventArgs e) => ApplyLanguage(english: false);
    private void LangEnClick(object sender, RoutedEventArgs e) => ApplyLanguage(english: true);

    private void ApplyLanguage(bool english)
    {
        _english = english;
        FlowDirection = english ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;

        T(WinSub, "Deep Disk Cleaner · الواجهة الرئيسية", "Deep Disk Cleaner · Main screen");
        T(GaugeTitleText, "مؤشر استخدام المساحة", "Space usage gauge");
        T(K1Label, "مساحة قابلة للتحرير", "Reclaimable space");
        T(K1Hint, "تُحسب بعد الفحص مباشرة", "Calculated right after scanning");
        T(K2Label, "ما تم تحريره (هذه الجلسة)", "Freed (this session)");
        T(K2Hint, "يُحتسب بعد أول حذف نهائي", "Counted after the first permanent deletion");
        T(K3Label, "الحجر الصحي (قابل للاستعادة)", "Quarantine (restorable)");
        T(K3Unit, " عنصر", " items");
        T(BtnScanText, "فحص (معاينة)", "Scan (preview)");
        T(BtnCleanText, "تنظيف المحدد", "Clean selected");
        T(BtnRefreshText, "تحديث البيانات", "Refresh data");
        T(BtnRestoreText, "استعادة الكل", "Restore all");
        T(BtnRecycleText, "إفراغ السلة", "Empty Recycle Bin");
        T(SecCatsText, "الفئات ونتائج المعاينة", "Categories & preview results");
        T(ChipAllT, "الكل", "All"); T(ChipSafeT, "آمن", "Safe"); T(ChipCautionT, "احتراسي", "Caution");
        T(HdrCat, "الفئة", "Category"); T(HdrSize, "الحجم", "Size"); T(HdrFiles, "الملفات", "Files");
        T(HdrSafety, "السلامة", "Safety"); T(HdrWhy, "لماذا؟", "Why?");
        T(SecQuarText, "الحجر الصحي — آخر العناصر", "Quarantine — recent items");
        T(QuarEmptyText, "الحجر صحي فارغ — كل شيء في مكانه", "Quarantine is empty — everything is in place");
        T(BtnPurgeText, "حذف نهائي…", "Delete permanently…");
        T(MiShareT, "مشاركة الأداة", "Share the tool"); T(MiShareD, "نسخ الرابط ومشاركته", "Copy the link and share it");
        T(MiAboutT, "حول الأداة", "About the tool"); T(MiAboutD, "الإصدار والتراخيص والفريق", "Version, licenses & team");
        T(MiSuiteT, "حزمة الأدوات", "Tools suite"); T(MiSuiteD, "أدوات الحزمة الخمس", "The five package tools");
        T(SetTitleText, "الإعدادات", "Settings");
        T(BtnBackText, "رجوع", "Back"); T(BtnSaveText, "حفظ", "Save");
        T(LblLang, "اللغة", "Language");
        T(LblLangDesc, "تبديل فوري — نفس مفتاح النافبار", "Instant switch — same as the navbar switch");
        T(LblTheme, "الستايل — داكن / فاتح", "Style — dark / light");
        T(LblThemeDesc, "نفس مفتاح النافبار", "Same as the navbar switch");
        T(LblFont, "حجم الخط", "Font size");
        T(LblFontDesc, "تكبير/تصغير الواجهة", "Enlarge / shrink the UI");
        T(LblTtl, "مدة الاحتفاظ في الحجر (أيام)", "Quarantine retention (days)");
        T(LblTtlDesc, "بعدها حذف نهائي بموافقتك", "then permanent deletion with your approval");
        T(LblDry, "المعاينة الإلزامية (Dry-Run)", "Mandatory preview (Dry-Run)");
        T(LblDryDesc, "مبدأ معماري — لا يمكن تعطيله أبدًا", "Architectural rule — can never be disabled");
        T(LblExcl, "القوائم المستثناة (لا تُمس أبدًا)", "Exclusion lists (never touched)");
        T(BtnAddExclText, "+ إضافة مجلد/نمط", "+ Add folder/pattern");
        T(SetNoteText,
            "تُحفظ الإعدادات للجلسة الحالية في هذه النسخة — الحفظ الدائم إلى ملف settings.json في مرحلته من الخطة.",
            "Settings last for the current session in this version — permanent saving to settings.json arrives at its planned stage.");
        UpdateLangButtons();
        UpdateDirtyUi();
    }

    private void T(TextBlock tb, string ar, string en) => tb.Text = _english ? en : ar;
    private void T(Run run, string ar, string en) => run.Text = _english ? en : ar;

    private void UpdateLangButtons()
    {
        BtnAr.FontWeight = _english ? FontWeights.Normal : FontWeights.Bold;
        BtnEn.FontWeight = _english ? FontWeights.Bold : FontWeights.Normal;
        BtnAr.Foreground = _english ? (Brush)FindResource("MutedBrush") : (Brush)FindResource("TextBrush");
        BtnEn.Foreground = _english ? (Brush)FindResource("TextBrush") : (Brush)FindResource("MutedBrush");
        BtnAr2.FontWeight = BtnAr.FontWeight;
        BtnEn2.FontWeight = BtnEn.FontWeight;
    }

    /* ═══════ القائمة ☰ — مشاركة · حول · الحزمة ═══════ */
    private void MenuClick(object sender, RoutedEventArgs e)
    {
        MenuPop.PlacementTarget = BtnMenu;
        MenuPop.IsOpen = true;
    }

    private void ShareClick(object sender, RoutedEventArgs e)
    {
        MenuPop.IsOpen = false;
        try
        {
            Clipboard.SetText(ToolUrl);
            ShowToast(_english ? "Tool link copied — share it with your team" : "تم نسخ رابط الأداة — شاركه مع فريقك");
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "DDCleaner");
        }
    }

    private void AboutClick(object sender, RoutedEventArgs e)
    {
        MenuPop.IsOpen = false;
        MessageBox.Show(
            _english
                ? "DDCleaner — Deep Disk Cleaner\nVersion 0.1.0 — Preview\nLicense: MIT\nWindows 10/11 · Portable\nNo ads · No telemetry"
                : "DDCleaner — Deep Disk Cleaner\nالإصدار 0.1.0 — Preview\nالترخيص: MIT\nويندوز 10/11 · وضع محمول\nبلا إعلانات أو تتبع",
            _english ? "About the tool" : "حول الأداة",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void SuiteClick(object sender, RoutedEventArgs e)
    {
        MenuPop.IsOpen = false;
        MessageBox.Show(
            _english
                ? "This tool is part of a 5-tool suite with a unified UI and license:\n\n• DDCleaner — disk cleaner (this tool)\n• Internet Guard — in development\n• DataBee — in development\n• SecureTunnel — in development\n• DevKit — in development"
                : "هذه الأداة جزء من حزمة من 5 أدوات بواجهة وترخيص موحّدين:\n\n• DDCleaner — تنظيف الأقراص (هذه الأداة)\n• Internet Guard — قيد التطوير\n• DataBee — قيد التطوير\n• SecureTunnel — قيد التطوير\n• DevKit — قيد التطوير",
            _english ? "Tools suite" : "حزمة الأدوات",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /* ═══════ فلترة الفئات: الكل / آمن / احتراسي ═══════ */
    private void FilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string tag) return;
        _filter = tag;
        _catsView?.Refresh();
        foreach (var chip in new[] { ChipAll, ChipSafe, ChipCaution })
        {
            bool active = Equals(chip.Tag, tag);
            chip.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
            chip.Foreground = (Brush)FindResource(active ? "TextBrush" : "MutedBrush");
        }
    }

    private void WhyClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: CategoryItem cat })
            MessageBox.Show(string.IsNullOrWhiteSpace(cat.Reason) ? cat.Name : cat.Reason,
                cat.Name, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /* ═══════ الحجر: استعادة فردية + حذف نهائي بتأكيد مزدوج ═══════ */
    private void RestoreOneClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: QuarantineChip chip }) return;
        var ok = _vm.RestoreOne(chip);
        ShowToast(ok
            ? (_english ? $"Restored \"{chip.FileName}\"" : $"استُعيد «{chip.FileName}»")
            : (_english ? $"Could not restore \"{chip.FileName}\"" : $"تعذرت استعادة «{chip.FileName}»"));
    }

    private void PurgeClick(object sender, RoutedEventArgs e)
    {
        if (_vm.QuarantineCount == 0)
        {
            ShowToast(_english ? "Quarantine is already empty" : "الحجر فارغ أصلًا");
            return;
        }
        var first = MessageBox.Show(
            _english ? "Delete everything in quarantine permanently? This cannot be undone."
                     : "حذف كل ما في الحجر الصحي نهائيًا؟ لا يمكن التراجع.",
            _english ? "Confirm" : "تأكيد", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No,
            MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        if (first != MessageBoxResult.Yes) return;
        var second = MessageBox.Show(
            _english ? "Are you absolutely sure? Last chance." : "هل أنت متأكد تمامًا؟ فرصة أخيرة للتراجع.",
            _english ? "Final confirmation" : "تأكيد أخير", MessageBoxButton.YesNo, MessageBoxImage.Stop, MessageBoxResult.No,
            MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        if (second != MessageBoxResult.Yes) return;

        var n = _vm.PurgeAllNow();
        ShowToast(_english ? $"Permanently deleted {n} files" : $"حُذف نهائيًا {n} ملفًا");
    }

    /* ═══════ الشاشتان: الرئيسية + الإعدادات (رجوع + حفظ مع تتبع التعديل) ═══════ */
    private void SettingsClick(object sender, RoutedEventArgs e) => ShowScreen(settings: true);

    private void ShowScreen(bool settings)
    {
        ScreenMain.Visibility = settings ? Visibility.Collapsed : Visibility.Visible;
        ScreenSettings.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
        if (!settings) _dirty = false;
        UpdateDirtyUi();
        T(WinSub,
            settings ? "Deep Disk Cleaner · الإعدادات" : "Deep Disk Cleaner · الواجهة الرئيسية",
            settings ? "Deep Disk Cleaner · Settings" : "Deep Disk Cleaner · Main screen");
    }

    private void BackClick(object sender, RoutedEventArgs e)
    {
        if (_dirty)
        {
            var answer = MessageBox.Show(
                _english ? "You have unsaved changes — go back without saving?"
                         : "لديك تغييرات غير محفوظة — هل تريد الرجوع دون حفظ؟",
                "DDCleaner", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes) return;
        }
        ShowScreen(settings: false);
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        _dirty = false;
        UpdateDirtyUi();
        ShowToast(_english ? "Settings saved for this session" : "تم حفظ الإعدادات لهذه الجلسة");
    }

    private void SettingChanged(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        SetTheme(ChkDark.IsChecked == true, markDirty: false);
        MarkDirty();
    }

    private void FontChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsInitialized || FsLabel is null) return;
        var v = e.NewValue / 100.0;
        ScaleHost.LayoutTransform = new ScaleTransform(v, v);
        FsLabel.Text = ((int)e.NewValue) + "%";
        MarkDirty();
    }

    private void TtlChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TtlLabel is null || !IsInitialized) return;
        TtlLabel.Text = ((int)e.NewValue).ToString();
        MarkDirty();
    }

    private void MarkDirty()
    {
        if (ScreenSettings is null || ScreenSettings.Visibility != Visibility.Visible) return;
        _dirty = true;
        UpdateDirtyUi();
    }

    private void UpdateDirtyUi()
    {
        BtnSave.IsEnabled = _dirty;
        DirtyHintText.Text = _english
            ? (_dirty ? "You have unsaved changes" : "All settings saved")
            : (_dirty ? "لديك تغييرات غير محفوظة" : "كل الإعدادات محفوظة");
        DirtyHintText.Foreground = (Brush)FindResource(_dirty ? "CautionBrush" : "MutedBrush");
    }

    /* ═══════ القوائم المستثناة (للجلسة الحالية) ═══════ */
    private void RenderExclusions()
    {
        ExclList.Items.Clear();
        foreach (var item in _exclusions)
        {
            var text = item;
            var remove = new Button
            {
                Content = "✕",
                FontSize = 10,
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(7, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = _english ? "Remove from exclusions" : "إزالة من المستثنيات"
            };
            remove.SetResourceReference(StyleProperty, "GhostBtn");
            remove.Click += (_, _) => { _exclusions.Remove(text); RenderExclusions(); MarkDirty(); };

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = text, FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight });
            row.Children.Add(remove);

            var chip = new Border
            {
                Child = row,
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(11, 4, 11, 4),
                Margin = new Thickness(3),
                BorderThickness = new Thickness(1)
            };
            chip.SetResourceReference(Border.BackgroundProperty, "Card2Brush");
            chip.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            ExclList.Items.Add(chip);
        }
    }

    private void AddExclClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Window
        {
            Title = _english ? "Add exclusion" : "إضافة استثناء",
            Width = 430,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            FlowDirection = FlowDirection,
            Background = Background
        };
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = _english ? "Enter a folder or pattern to never touch:" : "أدخل مجلدًا أو نمطًا لا يُمس أبدًا:",
            FontSize = 12.5,
            TextWrapping = TextWrapping.Wrap
        });
        var input = new TextBox { Margin = new Thickness(0, 10, 0, 12), FlowDirection = FlowDirection.LeftToRight };
        panel.Children.Add(input);
        var ok = new Button
        {
            Content = _english ? "Add" : "إضافة",
            Padding = new Thickness(16, 7, 16, 7),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        ok.SetResourceReference(StyleProperty, "PrimaryBtn");
        ok.Click += (_, _) =>
        {
            var v = input.Text.Trim();
            if (v.Length > 0) { _exclusions.Add(v); RenderExclusions(); MarkDirty(); }
            dlg.Close();
        };
        panel.Children.Add(ok);
        dlg.Content = panel;
        dlg.ShowDialog();
    }
}