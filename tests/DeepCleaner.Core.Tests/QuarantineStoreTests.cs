using DeepCleaner.Core.Cleaning;
using DeepCleaner.Core.Models;
using Xunit;

namespace DeepCleaner.Core.Tests;

public class QuarantineStoreTests
{
    [Fact]
    public void Quarantine_MovesFileAndWritesLog()
    {
        var workDir = CreateTempDir();
        var source = Path.Combine(workDir, "junk.tmp");
        File.WriteAllText(source, "temp data");
        var before = new FileInfo(source);

        var store = new QuarantineStore(Path.Combine(workDir, "quarantine"));
        var entry = store.Quarantine(new ScanItem(
            source, before.Length, SafetyLevel.Safe, "test.rule", "قاعدة اختبار", "اختبار"));

        Assert.False(File.Exists(source));
        Assert.True(File.Exists(entry.QuarantinePath));
        Assert.True(File.Exists(Path.Combine(store.Root, "quarantine-log.jsonl")));
    }

    [Fact]
    public void RestoreAll_ReturnsFileToOriginalLocation()
    {
        var workDir = CreateTempDir();
        var source = Path.Combine(workDir, "junk.tmp");
        File.WriteAllText(source, "temp data");

        var store = new QuarantineStore(Path.Combine(workDir, "quarantine"));
        store.Quarantine(new ScanItem(
            source, 9, SafetyLevel.Safe, "test.rule", "قاعدة اختبار", "اختبار"));

        var restored = store.RestoreAll();

        Assert.Single(restored);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void RestoreAll_DoesNotOverwriteExistingFile()
    {
        var workDir = CreateTempDir();
        var source = Path.Combine(workDir, "junk.tmp");
        File.WriteAllText(source, "original");

        var store = new QuarantineStore(Path.Combine(workDir, "quarantine"));
        store.Quarantine(new ScanItem(
            source, 8, SafetyLevel.Safe, "test.rule", "قاعدة اختبار", "اختبار"));

        File.WriteAllText(source, "recreated"); // المستخدم أنشأ ملفًا جديدًا بنفس المسار

        var restored = store.RestoreAll();

        Assert.Empty(restored); // لا نستبدل الموجود — سلامة أولًا
        Assert.Equal("recreated", File.ReadAllText(source));
    }

    private static string CreateTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dc-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
