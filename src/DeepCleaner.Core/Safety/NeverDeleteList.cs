namespace DeepCleaner.Core.Safety;

/// <summary>
/// قائمة "لا يُمس أبدًا": جذور نظامية ومجلدات مستخدم حرجة.
/// أي هدف تنظيف يقع تحت أحد هذه الجذور يُرفض، إلا إذا حملت القاعدة
/// allowUnderProtected = true بعد مراجعة بشرية (مثل %WINDIR%\Temp).
/// </summary>
public sealed class NeverDeleteList
{
    private readonly List<string> _protectedRoots;

    /// <summary>الجذور الافتراضية المحمية على ويندوز.</summary>
    public NeverDeleteList() : this(BuildDefaultRoots())
    {
    }

    /// <summary>للاختبارات: حقن جذور مخصصة.</summary>
    public NeverDeleteList(IEnumerable<string> protectedRoots)
    {
        _protectedRoots = protectedRoots
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(PathNormalizer.Expand)
            .ToList();
    }

    public IReadOnlyList<string> Roots => _protectedRoots;

    /// <summary>هل هذا المسار محمي؟</summary>
    public bool IsProtected(string path)
    {
        var normalized = PathNormalizer.Expand(path);
        return _protectedRoots.Any(root => PathNormalizer.IsUnder(normalized, root));
    }

    /// <summary>هل يسمح هذا المسار بالمسح رغم كونه محميًا؟ (الاستثناء الوحيد: قاعدة صريحة)</summary>
    public bool IsAllowed(string path, bool ruleAllowsProtected) =>
        ruleAllowsProtected || !IsProtected(path);

    private static IEnumerable<string> BuildDefaultRoots()
    {
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        yield return Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.System);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);

        if (!string.IsNullOrEmpty(userProfile))
        {
            yield return Path.Combine(userProfile, "Downloads");
            yield return Path.Combine(userProfile, "OneDrive");
            yield return Path.Combine(userProfile, "source", "repos"); // مستودعات VS الافتراضية
        }

        // مجلدات نظامية خاصة على كل قرص ثابت
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
        {
            yield return Path.Combine(drive.Name, "$Recycle.Bin");
            yield return Path.Combine(drive.Name, "System Volume Information");
        }
    }
}
