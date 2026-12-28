using DeepCleaner.Core.Safety;
using Xunit;

namespace DeepCleaner.Core.Tests;

public class NeverDeleteListTests
{
    [Fact]
    public void IsProtected_TrueForChildOfProtectedRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "dc-protected");
        var list = new NeverDeleteList([root]);

        Assert.True(list.IsProtected(Path.Combine(root, "Windows", "System32", "kernel32.dll")));
        Assert.True(list.IsProtected(root));
    }

    [Fact]
    public void IsProtected_FalseForUnrelatedPath()
    {
        var root = Path.Combine(Path.GetTempPath(), "dc-protected");
        var list = new NeverDeleteList([root]);

        Assert.False(list.IsProtected(Path.Combine(Path.GetTempPath(), "dc-temp", "x.tmp")));
    }

    [Fact]
    public void IsAllowed_HonorsRuleException()
    {
        var root = Path.Combine(Path.GetTempPath(), "dc-protected");
        var list = new NeverDeleteList([root]);
        var pathUnderRoot = Path.Combine(root, "Temp", "a.tmp");

        Assert.False(list.IsAllowed(pathUnderRoot, ruleAllowsProtected: false));
        Assert.True(list.IsAllowed(pathUnderRoot, ruleAllowsProtected: true));
    }
}
