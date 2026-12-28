using System.Text.Json;
using DeepCleaner.Core.Models;

namespace DeepCleaner.Core.Cleaning;

/// <summary>سجل عنصر واحد في الحجر الصحي.</summary>
public sealed record QuarantineEntry(
    Guid Id,
    string OriginalPath,
    string QuarantinePath,
    long SizeBytes,
    DateTime Utc,
    string RuleId,
    string FileName);

/// <summary>
/// الحجر الصحي: التنظيف الفعلي = نقل الملف إلى هنا مع سجل تراجع (JSONL)،
/// وليس حذفًا مباشرًا. أمر restore يعيد كل شيء إلى مكانه.
/// (المهمة T3.4: التراجع الانتقائي + التنظيف التلقائي بعد N يومًا)
/// </summary>
public sealed class QuarantineStore
{
    private readonly string _root;
    private readonly string _filesDir;
    private readonly string _logPath;

    public QuarantineStore(string rootDirectory)
    {
        _root = rootDirectory;
        _filesDir = Path.Combine(_root, "files");
        _logPath = Path.Combine(_root, "quarantine-log.jsonl");
        Directory.CreateDirectory(_filesDir);
    }

    public string Root => _root;

    /// <summary>نقل ملف إلى الحجر الصحي وتسجيله للتراجع.</summary>
    public QuarantineEntry Quarantine(ScanItem item)
    {
        if (!File.Exists(item.FullPath))
            throw new FileNotFoundException("الملف غير موجود (ربما حُذف أو نُقل أثناء الفحص)", item.FullPath);

        var entry = new QuarantineEntry(
            Guid.NewGuid(),
            item.FullPath,
            Path.Combine(_filesDir, $"{Guid.NewGuid():N}{GetSafeExtension(item.FullPath)}"),
            item.SizeBytes,
            DateTime.UtcNow,
            item.RuleId,
            Path.GetFileName(item.FullPath));

        // السجل أولًا: إن انقطع البرنامج لا يبقى ملف في الحجر بلا سجل
        File.AppendAllText(_logPath, JsonSerializer.Serialize(entry) + Environment.NewLine);
        File.Move(item.FullPath, entry.QuarantinePath);
        return entry;
    }

    /// <summary>إرجاع كل ما يمكن إرجاعه إلى مكانه الأصلي (لا يستبدل ملفًا موجودًا).</summary>
    public IReadOnlyList<QuarantineEntry> RestoreAll()
    {
        var restored = new List<QuarantineEntry>();
        if (!File.Exists(_logPath))
            return restored;

        foreach (var line in File.ReadLines(_logPath))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            QuarantineEntry? entry;
            try
            {
                entry = JsonSerializer.Deserialize<QuarantineEntry>(line);
            }
            catch (JsonException)
            {
                continue; // سجل تالف — نتجاوزه
            }

            if (entry is null || !File.Exists(entry.QuarantinePath))
                continue;
            if (File.Exists(entry.OriginalPath))
                continue; // السلامة أولًا: لا نستبدل ما وُجد في الموقع

            var originalDir = Path.GetDirectoryName(entry.OriginalPath);
            if (!string.IsNullOrEmpty(originalDir))
                Directory.CreateDirectory(originalDir);

            try
            {
                File.Move(entry.QuarantinePath, entry.OriginalPath);
                restored.Add(entry);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // فشل ملف واحد لا يوقف استعادة الباقي
            }
        }

        return restored;
    }

    /// <summary>استعادة عنصر واحد بعينه إلى مكانه الأصلي — لا يستبدل ملفًا موجودًا.</summary>
    public bool RestoreEntry(QuarantineEntry entry)
    {
        if (!File.Exists(entry.QuarantinePath))
            return false;
        if (File.Exists(entry.OriginalPath))
            return false; // السلامة أولًا: لا نستبدل ما وُجد في الموقع

        var originalDir = Path.GetDirectoryName(entry.OriginalPath);
        if (!string.IsNullOrEmpty(originalDir))
            Directory.CreateDirectory(originalDir);

        try
        {
            File.Move(entry.QuarantinePath, entry.OriginalPath);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>حذف نهائي لكل ما في مجلد الحجر. يُرجع عدد الملفات المحذوفة.</summary>
    public int PurgeAll()
    {
        var deleted = 0;
        foreach (var file in Directory.GetFiles(_filesDir))
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
                deleted++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // ملف مقفول: يبقى في الحجر
            }
        }

        return deleted;
    }

    /// <summary>قراءة آخر عناصر الحجر من السجل (الأحدث أولًا) — للعرض في الواجهة.</summary>
    public IReadOnlyList<QuarantineEntry> ReadRecent(int max)
    {
        var list = new List<QuarantineEntry>();
        if (!File.Exists(_logPath))
            return list;

        foreach (var line in File.ReadLines(_logPath))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            try
            {
                var entry = JsonSerializer.Deserialize<QuarantineEntry>(line);
                if (entry is not null)
                    list.Add(entry);
            }
            catch (JsonException)
            {
                // سجل تالف — نتجاوزه
            }
        }

        list.Reverse();
        return list.Take(max).ToList();
    }

    private static string GetSafeExtension(string path)
    {
        try
        {
            return Path.GetExtension(path);
        }
        catch (ArgumentException)
        {
            return string.Empty;
        }
    }
}
