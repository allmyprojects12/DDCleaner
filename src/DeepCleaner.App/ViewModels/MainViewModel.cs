using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using DeepCleaner.Core.Cleaning;
using DeepCleaner.Core.Models;
using DeepCleaner.Core.Rules;
using DeepCleaner.Core.Scanning;

namespace DeepCleaner.App.ViewModels;

/// <summary>فئة مجمّعة تظهر في جدول النتائج (مثل التصميم المعتمد).</summary>
public sealed class CategoryItem : INotifyPropertyChanged
{
    private bool _isSelected;

    public required string RuleId { get; init; }
    public required string Name { get; init; }
    public required long TotalBytes { get; init; }
    public required int FileCount { get; init; }
    public required string SafetyDisplay { get; init; }
    /// <summary>mفتاح التصفير: safe أو caution.</summary>
    public required string SafetyKey { get; init; }
    public required string Reason { get; init; }
    public required List<ScanItem> Items { get; init; }

    public string SizeDisplay => FormatBytes(TotalBytes);

    public bool IsSelected
    {
        get => _isSelected; // الآمن يُحدد افتراضيًا، الاحتراسي لا
        set { _isSelected = value; PropertyChanged?.Invoke(this, new(nameof(IsSelected))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1) { size /= 1024; unit++; }
        return $"{size:0.##} {units[unit]}";
    }
}

/// <summary>قرص ثابت للعرض في العداد.</summary>
public sealed class DriveItem
{
    public required string Name { get; init; }
    public required int UsedPct { get; init; }
    public required string FreeDisplay { get; init; }
}

/// <summary>عنصر في شريط الحجر — يحمل سجله للاستعادة الفردية.</summary>
public sealed class QuarantineChip
{
    public required QuarantineEntry Entry { get; init; }
    public string FileName => Entry.FileName;
    public string SizeDisplay => CategoryItem.FormatBytes(Entry.SizeBytes);
}

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly string _quarantineDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DeepCleaner", "Quarantine");

    private string _status = "اضغط «فحص» — الفحص للقراءة فقط ولا يحذف شيئًا.";
    private bool _isIdle = true;
    private string _scanTotalDisplay = "—";
    private long _sessionFreedBytes;
    private int _quarantineCount;

    public MainViewModel()
    {
        ScanCommand = new RelayCommand(() => Guard(ScanAsync));
        CleanCommand = new RelayCommand(() => Guard(CleanAsync));
        RestoreCommand = new RelayCommand(() => Guard(RestoreAsync));
        RefreshCommand = new RelayCommand(() => { RefreshDrives(); RefreshQuarantine(); return Task.CompletedTask; });
        RefreshDrives();
        RefreshQuarantine();
    }

    public ObservableCollection<CategoryItem> Categories { get; } = [];
    public ObservableCollection<DriveItem> Drives { get; } = [];
    public ObservableCollection<QuarantineChip> QuarantineRecent { get; } = [];

    public ICommand ScanCommand { get; }
    public ICommand CleanCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand RefreshCommand { get; }

    public string Status { get => _status; private set { _status = value; Notify(); } }
    public bool IsIdle { get => _isIdle; private set { _isIdle = value; Notify(); } }
    public string ScanTotalDisplay { get => _scanTotalDisplay; private set { _scanTotalDisplay = value; Notify(); } }
    public int QuarantineCount { get => _quarantineCount; private set { _quarantineCount = value; Notify(); } }

    public string SessionFreedDisplay =>
        _sessionFreedBytes == 0 ? "—" : CategoryItem.FormatBytes(_sessionFreedBytes);

    public event PropertyChangedEventHandler? PropertyChanged;

    private async Task Guard(Func<Task> action)
    {
        if (!IsIdle) return;
        IsIdle = false;
        try { await action(); }
        catch (Exception ex) { Status = $"خطأ: {ex.Message}"; }
        finally { IsIdle = true; }
    }

    private async Task ScanAsync()
    {
        Categories.Clear();
        Status = "جارٍ الفحص — قراءة فقط...";
        var report = await Task.Run(() => new DirectoryScanner().Scan(
            RulesEngine.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "rules"))));

        var groups = report.Items
            .Where(i => i.Safety != SafetyLevel.Forbidden)
            .GroupBy(i => i.RuleId)
            .OrderByDescending(g => g.Sum(i => i.SizeBytes));

        long total = 0;
        foreach (var g in groups)
        {
            var items = g.ToList();
            var first = items[0];
            var bytes = items.Sum(i => i.SizeBytes);
            total += bytes;
            Categories.Add(new CategoryItem
            {
                RuleId = g.Key,
                Name = first.RuleName,
                TotalBytes = bytes,
                FileCount = items.Count,
                SafetyDisplay = first.Safety == SafetyLevel.Safe ? "آمن" : "احتراسي",
                SafetyKey = first.Safety == SafetyLevel.Safe ? "safe" : "caution",
                Reason = first.Reason,
                Items = items,
                IsSelected = first.Safety == SafetyLevel.Safe // الآمن فقط يُحدد افتراضيًا
            });
        }

        ScanTotalDisplay = CategoryItem.FormatBytes(total);
        Status = $"اكتملت المعاينة: {ScanTotalDisplay} قابلة للتحرير في {Categories.Count} فئة — لم يُحذف شيء بعد.";
    }

    private async Task CleanAsync()
    {
        var selected = Categories.Where(c => c.IsSelected).SelectMany(c => c.Items).ToList();
        if (selected.Count == 0) { Status = "لم تحدد أي فئة."; return; }

        var megabytes = selected.Sum(i => i.SizeBytes) / 1048576.0;
        var answer = MessageBox.Show(
            $"نقل {selected.Count:N0} ملفًا ({megabytes:N1} MB) إلى الحجر الصحي؟\nقابل للاستعادة في أي وقت — والمساحة لا تتحرر إلا بعد الحذف النهائي.",
            "تأكيد النقل", MessageBoxButton.YesNo, MessageBoxImage.Warning,
            MessageBoxResult.No, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        if (answer != MessageBoxResult.Yes) return;

        var result = await Task.Run(() =>
            new Cleaner(new QuarantineStore(_quarantineDir)).Run(selected, dryRun: false));

        Categories.Clear();
        ScanTotalDisplay = "—";
        RefreshQuarantine();
        Status = $"نُقل {result.MovedCount:N0} ملفًا إلى الحجر وتُخطّي {result.SkippedCount:N0}.";
    }

    private async Task RestoreAsync()
    {
        var count = await Task.Run(() => new QuarantineStore(_quarantineDir).RestoreAll().Count);
        RefreshQuarantine();
        Status = count > 0 ? $"استُعيد {count:N0} ملفًا إلى مواقعها." : "الحجر فارغ — لا شيء لاستعادته.";
    }

    /// <summary>استعادة عنصر واحد من شريط الحجر.</summary>
    public bool RestoreOne(QuarantineChip chip)
    {
        var ok = new QuarantineStore(_quarantineDir).RestoreEntry(chip.Entry);
        RefreshQuarantine();
        Status = ok ? $"استُعيد «{chip.FileName}» إلى مكانه." : $"تعذرت استعادة «{chip.FileName}» — ربما الموقع مشغول أو موجود.";
        return ok;
    }

    /// <summary>حذف نهائي لكل الحجر — يُستدعى بعد التأكيد المزدوج من الواجهة.</summary>
    public int PurgeAllNow()
    {
        var store = new QuarantineStore(_quarantineDir);
        var all = store.ReadRecent(int.MaxValue);
        var bytes = all.Sum(e => e.SizeBytes);
        var deleted = store.PurgeAll();
        _sessionFreedBytes += bytes;
        Notify(nameof(SessionFreedDisplay));
        RefreshQuarantine();
        Status = $"حُذف نهائيًا {deleted:N0} ملفًا — تحررت {CategoryItem.FormatBytes(bytes)}.";
        return deleted;
    }

    private void RefreshDrives()
    {
        Drives.Clear();
        foreach (var d in DriveInfo.GetDrives())
        {
            if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
            var used = d.TotalSize - d.TotalFreeSpace;
            var pct = d.TotalSize > 0 ? (int)(used * 100 / d.TotalSize) : 0;
            Drives.Add(new DriveItem
            {
                Name = d.Name.TrimEnd('\\'),
                UsedPct = pct,
                FreeDisplay = CategoryItem.FormatBytes(d.TotalFreeSpace) + " متبقية"
            });
        }
    }

    private void RefreshQuarantine()
    {
        QuarantineRecent.Clear();
        var store = new QuarantineStore(_quarantineDir);
        foreach (var e in store.ReadRecent(6))
            QuarantineRecent.Add(new QuarantineChip { Entry = e });
        QuarantineCount = store.ReadRecent(int.MaxValue).Count;
    }

    private void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new(name));
}
