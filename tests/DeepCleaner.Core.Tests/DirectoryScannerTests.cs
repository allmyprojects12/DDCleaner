using DeepCleaner.Core.Models;
using DeepCleaner.Core.Scanning;
using Xunit;

namespace DeepCleaner.Core.Tests;

/// <summary>
/// اختبارات المسح — تحمي من الانحدار في فلترة العمر ورفض المسارات المحمية.
/// (كُتبت بعد اكتشاف خطأ حقيقي: قاعدة بلا ageDays كانت تُرجع صفر ملفات)
/// </summary>
public sealed class DirectoryScannerTests
{
    private static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dc-scan-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static CleanupRule Rule(string path, int? ageDays = null) => new()
    {
        Id = "test.rule",
        Name = "test rule",
        Safety = "safe",
        Reason = "unit test",
        Targets = [new CleanupTarget { Path = path, AgeDays = ageDays }]
    };

    [Fact]
    public void Scan_WithoutAgeDays_FindsAllFiles()
    {
        var dir = NewTempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "a.tmp"), "a");
            File.WriteAllText(Path.Combine(dir, "b.tmp"), "b");

            var report = new DirectoryScanner().Scan([Rule(dir)]);

            Assert.Equal(2, report.Items.Count);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Scan_WithAgeDays_SkipsFreshFiles()
    {
        var dir = NewTempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "fresh.tmp"), "x");

            var report = new DirectoryScanner().Scan([Rule(dir, ageDays: 7)]);

            Assert.Empty(report.Items);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Scan_ProtectedPath_ReturnsNothing()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var report = new DirectoryScanner().Scan([Rule(windows, ageDays: 0)]);

        Assert.Empty(report.Items);
    }

    [Fact]
    public void Scan_ExcludePattern_SkipsMatchingNames()
    {
        var dir = NewTempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "keep.tmp"), "k");
            File.WriteAllText(Path.Combine(dir, "skip.me"), "s");

            var rule = Rule(dir) with { Exclude = ["*.me"] };
            var report = new DirectoryScanner().Scan([rule]);

            Assert.Single(report.Items);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}