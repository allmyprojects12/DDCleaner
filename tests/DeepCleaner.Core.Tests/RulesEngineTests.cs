using DeepCleaner.Core.Rules;
using Xunit;

namespace DeepCleaner.Core.Tests;

public class RulesEngineTests
{
    [Fact]
    public void LoadFromDirectory_ParsesValidPack()
    {
        var dir = CreateTempRulesDir("""
            [
              {
                "id": "test.temp",
                "name": "ملفات مؤقتة",
                "safety": "safe",
                "reason": "كاش يُعاد بناؤه",
                "targets": [ { "path": "%TEMP%", "ageDays": 2 } ],
                "exclude": [ "*.download" ]
              }
            ]
            """);

        var rules = RulesEngine.LoadFromDirectory(dir);

        var rule = Assert.Single(rules);
        Assert.Equal("test.temp", rule.Id);
        Assert.Equal(Models.SafetyLevel.Safe, rule.SafetyLevel);
        Assert.True(rule.IsExcluded("x.download"));
        Assert.False(rule.IsExcluded("x.tmp"));
    }

    [Fact]
    public void LoadFromDirectory_ThrowsOnDuplicateIds()
    {
        var dir = CreateTempRulesDir("""
            [
              { "id": "dup", "name": "A", "safety": "safe", "targets": [ { "path": "%TEMP%" } ] },
              { "id": "dup", "name": "B", "safety": "safe", "targets": [ { "path": "%TEMP%" } ] }
            ]
            """);

        Assert.Throws<InvalidDataException>(() => RulesEngine.LoadFromDirectory(dir));
    }

    [Fact]
    public void LoadFromDirectory_MissingDirectory_Throws()
    {
        Assert.Throws<DirectoryNotFoundException>(() =>
            RulesEngine.LoadFromDirectory(Path.Combine(Path.GetTempPath(), "dc-missing-" + Guid.NewGuid())));
    }

    private static string CreateTempRulesDir(string json)
    {
        var dir = Path.Combine(Path.GetTempPath(), "dc-rules-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "pack.json"), json);
        return dir;
    }
}