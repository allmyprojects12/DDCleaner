using System.Collections.Concurrent;
using System.Diagnostics;
using DeepCleaner.Core.Models;
using DeepCleaner.Core.Safety;

namespace DeepCleaner.Core.Scanning;

/// <summary>
/// مسح متوازٍ للأهداف المحددة في القواعد: يفلتر حسب العمر والاستثناءات
/// ويحترم قائمة Never-Delete. المسح قراءة فقط — لا يحذف شيئًا أبدًا.
/// (المهمة T5.1: استبدال التحجيم بمسح MFT/USN فائق السرعة)
/// </summary>
public sealed class DirectoryScanner
{
    private readonly NeverDeleteList _neverDelete;

    public DirectoryScanner() : this(new NeverDeleteList())
    {
    }

    public DirectoryScanner(NeverDeleteList neverDelete)
    {
        _neverDelete = neverDelete;
    }

    public ScanReport Scan(IReadOnlyList<CleanupRule> rules)
    {
        var stopwatch = Stopwatch.StartNew();
        var items = new ConcurrentBag<ScanItem>();

        Parallel.ForEach(rules, rule =>
        {
            foreach (var target in rule.Targets)
            {
                ScanTarget(rule, target, items);
            }
        });

        var list = items.ToArray();
        return new ScanReport(list, list.Sum(i => i.SizeBytes), stopwatch.Elapsed);
    }

    private void ScanTarget(CleanupRule rule, CleanupTarget target, ConcurrentBag<ScanItem> items)
    {
        // توسيع متغيرات البيئة أولًا، ثم توسيع علامات البدل (مثل Profiles\*\cache2)
        var rawRoot = Environment.ExpandEnvironmentVariables(target.Path.Trim());

        foreach (var concreteRoot in ExpandWildcardRoots(rawRoot))
            ScanConcreteTarget(rule, target, concreteRoot, items);
    }

    private void ScanConcreteTarget(CleanupRule rule, CleanupTarget target, string rawRoot, ConcurrentBag<ScanItem> items)
    {
        var root = PathNormalizer.Expand(rawRoot);

        if (root.Length == 0 || !Directory.Exists(root))
            return;

        // بوابة السلامة: رفض أي هدف تحت مسار محمي إلا باستثناء صريح في القاعدة
        if (!_neverDelete.IsAllowed(root, rule.AllowUnderProtected))
            return;

        // إن لم تحدد القاعدة ageDays فلا حدّ عمري إطلاقًا.
        // (خطأ سابق: كان MinValue فتُستبعد كل الملفات لأنها أحدث منه دائمًا)
        DateTime? cutoffUtc = target.AgeDays is int days && days > 0
            ? DateTime.UtcNow - TimeSpan.FromDays(days)
            : null;

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(root, "*", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.None // تشمل المخفية والجهازية
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var file in files)
        {
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists)
                    continue;
                if (cutoffUtc is DateTime cut && info.LastWriteTimeUtc > cut)
                    continue;
                if (rule.IsExcluded(info.Name))
                    continue;

                items.Add(new ScanItem(
                    info.FullName,
                    info.Length,
                    rule.SafetyLevel,
                    rule.Id,
                    rule.Name,
                    rule.Reason));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FileNotFoundException)
            {
                // ملف مستخدم أو اختفى أثناء المسح — تجاهله بأمان
            }
        }
    }

    /// <summary>
    /// توسيع بسيط لعلامة بدل واحدة في مقطع مسار (مثل ...Profiles\*\cache2):
    /// يُرجع المسارات المطابقة الفعلية.
    /// </summary>
    private static IEnumerable<string> ExpandWildcardRoots(string root)
    {
        if (!root.Contains('*'))
        {
            yield return root;
            yield break;
        }

        var separators = new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
        var segments = root.Split(separators, StringSplitOptions.None);
        var starIndex = Array.FindIndex(segments, s => s.Contains('*'));

        if (starIndex < 0)
        {
            yield return root;
            yield break;
        }

        var parent = string.Join(Path.DirectorySeparatorChar, segments.Take(starIndex));
        var pattern = segments[starIndex];
        var suffix = string.Join(Path.DirectorySeparatorChar, segments.Skip(starIndex + 1));

        if (parent.Length == 0 || !Directory.Exists(parent))
            yield break;

        IEnumerable<string> matches;
        try
        {
            matches = Directory.EnumerateDirectories(parent, pattern).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        foreach (var match in matches)
        {
            var candidate = suffix.Length > 0 ? Path.Combine(match, suffix) : match;
            if (Directory.Exists(candidate))
                yield return candidate;
        }
    }
}