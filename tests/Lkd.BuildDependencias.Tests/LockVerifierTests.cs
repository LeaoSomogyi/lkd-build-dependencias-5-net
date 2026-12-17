using Lkd.BuildDependencias.Core;

namespace Lkd.BuildDependencias.Tests;

/// <summary>Core. Os mesmos casos do <c>LockVerifierTest</c> do repo Java.</summary>
public sealed class LockVerifierTests
{
    private static readonly Dependency[] Resolved = [new("bson", "3.14.1", false), new("driver", "3.14.1", true)];

    [Fact]
    public void Same_versions_are_in_sync()
    {
        var report = LockVerifier.Verify(
            new Dictionary<string, string> { ["driver"] = "3.14.1", ["bson"] = "3.14.1" },
            Resolved);

        Assert.True(report.InSync);
        Assert.Equal(2, report.Locked);
        Assert.Equal(2, report.Resolved);
        Assert.Empty(report.Drift);
    }

    [Fact]
    public void Different_version_is_drift()
    {
        var report = LockVerifier.Verify(
            new Dictionary<string, string> { ["driver"] = "3.14.1", ["bson"] = "3.13.0" },
            Resolved);

        Assert.False(report.InSync);
        Assert.Equal(new LockDrift("bson", "3.13.0", "3.14.1"), Assert.Single(report.Drift));
    }

    [Fact]
    public void Package_missing_from_the_lock_is_drift_with_null_locked()
    {
        var report = LockVerifier.Verify(new Dictionary<string, string> { ["driver"] = "3.14.1" }, Resolved);

        Assert.False(report.InSync);
        Assert.Equal(1, report.Locked);
        Assert.Equal(new LockDrift("bson", null, "3.14.1"), Assert.Single(report.Drift));
    }

    [Fact]
    public void Extra_package_in_the_lock_is_not_drift()
    {
        var report = LockVerifier.Verify(
            new Dictionary<string, string> { ["driver"] = "3.14.1", ["bson"] = "3.14.1", ["build-only"] = "1.0.0" },
            Resolved);

        Assert.True(report.InSync);
        Assert.Equal(3, report.Locked);
        Assert.Equal(2, report.Resolved);
    }

    [Fact]
    public void Empty_lock_reports_everything_in_ordinal_order()
    {
        var report = LockVerifier.Verify(new Dictionary<string, string>(), new[] { Resolved[1], Resolved[0] });

        Assert.Equal(new[] { "bson", "driver" }, report.Drift.Select(d => d.Name));
    }
}
