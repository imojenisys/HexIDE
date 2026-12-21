using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HexIDE.Addins;

namespace HexIDE.Integration.Tests.Controls;

/// <summary>
/// Spike for #7491's tasks.md 1.4: does a look's package that doesn't carry Classic.Avalonia.Theme bind to the host's
/// copy through <see cref="AddinLoadContext"/>, with nothing added to <c>MustShareWithHost</c>? Scratch only: not for
/// merging.
/// </summary>
public class LookBindingSpikeTests
{
    private static readonly Assembly Host = typeof(Classic.Avalonia.Theme.ClassicBorderDecorator).Assembly;

    private static AddinManifest ManifestListing(params string[] files) => new()
    {
        Id = "com.example.look",
        Files = files.Select(f => new AddinFileHash { Path = f, Sha256 = new string('0', 64) }).ToArray(),
    };

    [Fact]
    public void A_package_without_its_own_copy_binds_to_the_host_copy()
    {
        AddinLoadContext.MustShareWithHost("Classic.Avalonia.Theme").Should().BeFalse("the design adds nothing to the shared list");
        var alc = new AddinLoadContext(AppContext.BaseDirectory, ManifestListing("Contoso.Look.dll"));

        var resolved = alc.LoadFromAssemblyName(new AssemblyName("Classic.Avalonia.Theme"));

        resolved.Should().BeSameAs(Host);
    }

    [Fact]
    public void An_older_version_request_binds_to_the_host_copy()
    {
        var alc = new AddinLoadContext(AppContext.BaseDirectory, ManifestListing("Contoso.Look.dll"));

        var resolved = alc.LoadFromAssemblyName(new AssemblyName("Classic.Avalonia.Theme, Version=12.0.0.0"));

        resolved.Should().BeSameAs(Host);
    }

    [Fact]
    public void A_newer_version_request_does_not_bind()
    {
        var alc = new AddinLoadContext(AppContext.BaseDirectory, ManifestListing("Contoso.Look.dll"));
        var newer = new Version(Host.GetName().Version!.Major, Host.GetName().Version!.Minor + 1, 0, 0);

        var load = () => alc.LoadFromAssemblyName(new AssemblyName($"Classic.Avalonia.Theme, Version={newer}"));

        load.Should().Throw<IOException>("the default context won't bind a request newer than what it has");
    }

    [Fact]
    public void A_package_carrying_its_own_copy_gets_a_second_one()
    {
        // Why the design refuses a carried copy: it would load beside the host's under the same avares:// name.
        var alc = new AddinLoadContext(AppContext.BaseDirectory, ManifestListing("Classic.Avalonia.Theme.dll"));

        var resolved = alc.LoadFromAssemblyName(new AssemblyName("Classic.Avalonia.Theme"));

        resolved.Should().NotBeSameAs(Host);
        resolved.GetName().Name.Should().Be(Host.GetName().Name);
    }
}
