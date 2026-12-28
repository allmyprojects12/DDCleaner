using System.Runtime.InteropServices;
using System.Text;

namespace DeepCleaner.Core.Safety;

/// <summary>
/// تطبيع المسارات قبل أي قرار حذف:
/// توسيع متغيرات البيئة، حل الأسماء القصيرة 8.3، توحيد الفواصل، المقارنة الآمنة.
/// </summary>
public static class PathNormalizer
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetLongPathNameW(string shortPath, StringBuilder longPath, uint bufferLength);

    /// <summary>توسيع %VARS% ثم الحصول على المسار الكامل ثم إزالة الفواصل الطرفية.</summary>
    public static string Expand(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        var expanded = Environment.ExpandEnvironmentVariables(path.Trim());
        expanded = ToLongPath(expanded);

        try
        {
            expanded = Path.GetFullPath(expanded);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            // نحتفظ بالمسار كما هو إذا تعذر تطبيعه
        }

        return TrimEndingSeparators(expanded);
    }

    /// <summary>تحويل الأسماء القصيرة (PROGRA~1) إلى أسماء طويلة — Windows فقط.</summary>
    public static string ToLongPath(string path)
    {
        if (!OperatingSystem.IsWindows() || !path.Contains('~'))
            return path;

        var buffer = new StringBuilder(1024);
        uint length = GetLongPathNameW(path, buffer, (uint)buffer.Capacity);

        if (length > buffer.Capacity)
        {
            buffer.Capacity = (int)length;
            length = GetLongPathNameW(path, buffer, length);
        }

        return length == 0 ? path : buffer.ToString();
    }

    /// <summary>إزالة الفواصل الطرفية مع الحفاظ على جذر القرص.</summary>
    public static string TrimEndingSeparators(string path)
    {
        if (string.IsNullOrEmpty(path))
            return path;

        var root = Path.GetPathRoot(path) ?? string.Empty;
        return path.Length > root.Length
            ? path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            : path;
    }

    /// <summary>هل يقع path تحت root (أو يساويه)؟ مقارنة غير حساسة لحالة الأحرف.</summary>
    public static bool IsUnder(string path, string root)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root))
            return false;

        var p = TrimEndingSeparators(path);
        var r = TrimEndingSeparators(root);

        if (p.Equals(r, StringComparison.OrdinalIgnoreCase))
            return true;

        return p.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || p.StartsWith(r + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
