using DeepCleaner.Core.Cleaning;
using DeepCleaner.Core.Models;
using DeepCleaner.Core.Rules;
using DeepCleaner.Core.Scanning;

namespace DeepCleaner.Cli;

/// <summary>
/// deepcleaner scan | clean | restore  [--rules DIR] [--json] [--yes]
///
/// السلوك الافتراضي آمن تمامًا:
/// - scan   = قراءة فقط (معاينة)
/// - clean  = معاينة أيضًا! التنفيذ الفعلي يتطلب --yes (والنتيجة قابلة للتراجع)
/// - restore= إرجاع كل ما في الحجر الصحي
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("DeepCleaner يعمل على Windows فقط.");
            return 1;
        }

        if (args.Length == 0)
        {
            PrintHelp();
            return 1;
        }

        var command = args[0].ToLowerInvariant();
        var rulesDir = Path.Combine(AppContext.BaseDirectory, "rules");
        var json = false;
        var yes = false;

        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--rules" when i + 1 < args.Length:
                    rulesDir = args[++i];
                    break;
                case "--json":
                    json = true;
                    break;
                case "--yes":
                    yes = true;
                    break;
                default:
                    Console.Error.WriteLine($"معيار غير معروف: {args[i]}");
                    PrintHelp();
                    return 1;
            }
        }

        try
        {
            return command switch
            {
                "scan" => RunScan(rulesDir, json),
                "clean" => RunClean(rulesDir, json, yes),
                "restore" => RunRestore(),
                _ => FailUnknown(command)
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or InvalidDataException or DirectoryNotFoundException)
        {
            Console.Error.WriteLine($"خطأ: {ex.Message}");
            return 2;
        }
    }

    private static int RunScan(string rulesDir, bool json)
    {
        var report = ScanCore(rulesDir);

        if (json)
        {
            Console.WriteLine(JsonSerializeReport(report));
        }
        else
        {
            PrintReport(report);
            Console.WriteLine();
            Console.WriteLine("وضع المعاينة — لم يُحذف أي شيء. للتنفيذ: clean --yes");
        }

        return 0;
    }

    private static int RunClean(string rulesDir, bool json, bool yes)
    {
        var report = ScanCore(rulesDir);

        if (!yes)
        {
            PrintReport(report);
            Console.WriteLine();
            Console.WriteLine("⚠️  هذه معاينة فقط. أضف --yes للتنفيذ الفعلي (نقل إلى الحجر الصحي — قابل للتراجع).");
            return 0;
        }

        var quarantineDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DeepCleaner", "Quarantine");

        var result = new Cleaner(new QuarantineStore(quarantineDir)).Run(report.Items, dryRun: false);

        Console.WriteLine($"✅ تم نقل {result.MovedCount:N0} ملفًا إلى الحجر الصحي — {FormatBytes(result.FreedBytes)}.");
        if (result.SkippedCount > 0)
            Console.WriteLine($"⏭️  تُجاهِل {result.SkippedCount:N0} ملفًا (مستخدم أو محمي).");
        Console.WriteLine($"↩️  للتراجع في أي وقت: deepcleaner restore");
        return 0;
    }

    private static int RunRestore()
    {
        var quarantineDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DeepCleaner", "Quarantine");

        var restored = new QuarantineStore(quarantineDir).RestoreAll();
        Console.WriteLine($"↩️  تمت إعادة {restored.Count:N0} ملفًا إلى مواقعها الأصلية.");
        return 0;
    }

    private static ScanReport ScanCore(string rulesDir)
    {
        Console.Error.WriteLine($"جارٍ تحميل القواعد من: {rulesDir}");
        var rules = RulesEngine.LoadFromDirectory(rulesDir);
        Console.Error.WriteLine($"جارٍ المسح ({rules.Count} قاعدة)...");
        return new DirectoryScanner().Scan(rules);
    }

    private static void PrintReport(ScanReport report)
    {
        Console.WriteLine();
        Console.WriteLine($"{"السلامة",-8} {"الحجم",10}  القاعدة / الملف");
        Console.WriteLine(new string('-', 70));

        foreach (var group in report.Items
                     .OrderByDescending(i => i.SizeBytes)
                     .GroupBy(i => i.RuleName)
                     .Take(30))
        {
            var total = group.Sum(i => i.SizeBytes);
            Console.WriteLine($"[{SafetyText(group.First().Safety),-6}] {FormatBytes(total),10}  {group.Key}  ({group.Count():N0} ملف)");

            foreach (var item in group.OrderByDescending(i => i.SizeBytes).Take(5))
                Console.WriteLine($"{"",-8} {FormatBytes(item.SizeBytes),10}   {item.FullPath}");
        }

        Console.WriteLine(new string('-', 70));
        Console.WriteLine($"الإجمالي: {report.Items.Count:N0} ملف — {FormatBytes(report.TotalBytes)} في {report.Elapsed.TotalSeconds:F1} ثانية");
    }

    private static string JsonSerializeReport(ScanReport report)
    {
        var payload = new
        {
            totalFiles = report.Items.Count,
            totalBytes = report.TotalBytes,
            elapsedSeconds = report.Elapsed.TotalSeconds,
            items = report.Items.Select(i => new
            {
                path = i.FullPath,
                size = i.SizeBytes,
                safety = SafetyText(i.Safety),
                rule = i.RuleId
            })
        };
        return System.Text.Json.JsonSerializer.Serialize(payload, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
    }

    private static string SafetyText(SafetyLevel level) => level switch
    {
        SafetyLevel.Safe => "آمن",
        SafetyLevel.Caution => "احتراسي",
        _ => "ممنوع"
    };

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }
        return $"{size:0.##} {units[unit]}";
    }

    private static int FailUnknown(string command)
    {
        Console.Error.WriteLine($"أمر غير معروف: {command}");
        PrintHelp();
        return 1;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            DeepCleaner — أداة تنظيف أقراص ويندوز (وضع المعاينة افتراضيًا)

            الاستخدام:
              deepcleaner scan              فحص وعرض النتائج (قراءة فقط)
              deepcleaner clean [--yes]     معاينة، أو تنظيف فعلي مع --yes
              deepcleaner restore           إرجاع كل ما في الحجر الصحي

            الخيارات:
              --rules <dir>   مجلد القواعد (الافتراضي: rules بجانب التنفيذي)
              --json          إخراج JSON (للاستهلاك الآلي)
              --yes           تنفيذ فعلي (بدونه: معاينة فقط)
            """);
    }
}
