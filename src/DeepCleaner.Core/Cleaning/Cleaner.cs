using DeepCleaner.Core.Models;

namespace DeepCleaner.Core.Cleaning;

/// <summary>نتيجة عملية التنظيف.</summary>
public sealed record CleanResult(int MovedCount, int SkippedCount, long FreedBytes, bool DryRun);

/// <summary>
/// خط أنابيب التنظيف الآمن:
/// عنصر → فحص الوجود → [إعادة تحقق بالمعرّف — T3.1] → حجر صحي → سجل تراجع.
/// </summary>
public sealed class Cleaner(QuarantineStore quarantine)
{
    public CleanResult Run(IReadOnlyList<ScanItem> items, bool dryRun)
    {
        int moved = 0, skipped = 0;
        long freed = 0;

        foreach (var item in items)
        {
            // TODO(T3.1): إعادة التحقق بمعرّف الملف (File ID + Volume Serial) لحظة النقل
            // لمنع هجمات استبدال الملف بين الفحص والتنظيف (TOCTOU). انظر خطة العمل.

            try
            {
                if (!File.Exists(item.FullPath))
                {
                    skipped++;
                    continue;
                }

                if (!dryRun)
                    quarantine.Quarantine(item);

                moved++;
                freed += item.SizeBytes;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FileNotFoundException)
            {
                skipped++; // ملف مستخدم أو بلا صلاحيات — تجاوزه بأمان
            }
        }

        return new CleanResult(moved, skipped, freed, dryRun);
    }
}
