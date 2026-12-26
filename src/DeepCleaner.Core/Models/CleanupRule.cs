using System.IO.Enumeration;
using System.Text.Json.Serialization;

namespace DeepCleaner.Core.Models;

/// <summary>هدف واحد داخل قاعدة التنظيف (مجلد أو نمط مسار).</summary>
public sealed record CleanupTarget
{
    [JsonPropertyName("path")]
    public required string Path { get; init; }

    /// <summary>لا يُحذف ما هو أحدث من هذا العدد من الأيام (اختياري).</summary>
    [JsonPropertyName("ageDays")]
    public int? AgeDays { get; init; }
}

/// <summary>
/// قاعدة تنظيف تصريحية تُحمَّل من ملف JSON في مجلد rules/.
/// مثال:
/// { "id": "x", "name": "y", "safety": "safe", "targets": [ { "path": "%TEMP%", "ageDays": 2 } ] }
/// </summary>
public sealed record CleanupRule
{
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>"safe" | "caution" | "forbidden"</summary>
    [JsonPropertyName("safety")]
    public required string Safety { get; init; }

    /// <summary>لماذا هذا التنظيف آمن؟ (يُعرض للمستخدم — التعليل).</summary>
    [JsonPropertyName("reason")]
    public string Reason { get; init; } = string.Empty;

    [JsonPropertyName("targets")]
    public required List<CleanupTarget> Targets { get; init; }

    /// <summary>أنماط استثناء بسيطة لاسم الملف، مثل: "*.download"</summary>
    [JsonPropertyName("exclude")]
    public List<string> Exclude { get; init; } = [];

    /// <summary>
    /// السماح بالمسح داخل مسار محمي (مثل %WINDIR%\Temp) — فقط للقواعد المدققة.
    /// </summary>
    [JsonPropertyName("allowUnderProtected")]
    public bool AllowUnderProtected { get; init; }

    /// <summary>التعامل مع الملفات المستخدمة: "skip" (الافتراضي) | "retry" | "reboot" (المهمة T3.3)</summary>
    [JsonPropertyName("inUsePolicy")]
    public string InUsePolicy { get; init; } = "skip";

    [JsonIgnore]
    public SafetyLevel SafetyLevel => ParseSafety(Safety);

    /// <summary>هل اسم الملف مستثنى حسب أنماط Exclude؟</summary>
    public bool IsExcluded(string fileName) =>
        Exclude.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, fileName, ignoreCase: true));

    private static SafetyLevel ParseSafety(string value) => value.ToLowerInvariant() switch
    {
        "safe" => SafetyLevel.Safe,
        "caution" => SafetyLevel.Caution,
        _ => SafetyLevel.Forbidden
    };
}
