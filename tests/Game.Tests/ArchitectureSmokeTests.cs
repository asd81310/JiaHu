using FluentAssertions;
using JiaHu.Core;

namespace Game.Tests;

public class ArchitectureSmokeTests
{
    [Fact]
    public void CoreInfo_ShouldExposeExpectedBannerAndSchemaVersion()
    {
        CoreInfo.SchemaVersion.Should().BeGreaterThanOrEqualTo(1);
        CoreInfo.GetBootBanner().Should().Contain("JiaHu.Core");
    }

    [Fact]
    public void GameCore_ShouldNotReferenceGodotAssemblies()
    {
        var referencedAssemblies = typeof(CoreInfo).Assembly.GetReferencedAssemblies();

        referencedAssemblies
            .Select(a => a.Name)
            .Should()
            .NotContain(name => name != null && name.StartsWith("Godot", StringComparison.OrdinalIgnoreCase));
    }
}
