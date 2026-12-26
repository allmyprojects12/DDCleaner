namespace DeepCleaner.Core.Models;

/// <summary>ملف واحد عُثر عليه أثناء المسح.</summary>
public sealed record ScanItem(
    string FullPath,
    long SizeBytes,
    SafetyLevel Safety,
    string RuleId,
    string RuleName,
    string Reason);

/// <summary>تقرير المسح الكامل.</summary>
public sealed record ScanReport(
    IReadOnlyList<ScanItem> Items,
    long TotalBytes,
    TimeSpan Elapsed)
{
    public static ScanReport Empty { get; } = new([], 0, TimeSpan.Zero);
}
