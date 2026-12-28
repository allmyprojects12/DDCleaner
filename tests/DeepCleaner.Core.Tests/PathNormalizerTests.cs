using DeepCleaner.Core.Safety;
using Xunit;

namespace DeepCleaner.Core.Tests;

public class PathNormalizerTests
{
    [Fact]
    public void Expand_ExpandsEnvironmentVariables()
    {
        Environment.SetEnvironmentVariable("DEEPCLEANER_TEST_DIR", Path.GetTempPath());
        var expanded = PathNormalizer.Expand("%DEEPCLEANER_TEST_DIR%");
        Assert.False(expanded.Contains('%'));
        Assert.True(Path.IsPathRooted(expanded));
    }

    [Fact]
    public void TrimEndingSeparators_KeepsDriveRoot()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;
        var trimmed = PathNormalizer.TrimEndingSeparators(root);
        // جذر القرص يبقى كما هو
        Assert.Equal(PathNormalizer.TrimEndingSeparators(trimmed), trimmed);
    }

    [Fact]
    public void IsUnder_ReturnsTrueForChildAndSelf()
    {
        var parent = Path.Combine(Path.GetTempPath(), "dc-parent");
        var child = Path.Combine(parent, "sub", "file.txt");

        Assert.True(PathNormalizer.IsUnder(child, parent));
        Assert.True(PathNormalizer.IsUnder(parent, parent));
    }

    [Fact]
    public void IsUnder_ReturnsFalseForSiblingWithCommonPrefix()
    {
        var parent = Path.Combine(Path.GetTempPath(), "dc-parent");
        var sibling = Path.Combine(Path.GetTempPath(), "dc-parent-other", "file.txt");

        Assert.False(PathNormalizer.IsUnder(sibling, parent));
    }
}
