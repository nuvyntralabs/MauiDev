using MauiDev;
using MauiDev.Checks;
using MauiDev.Tests.Fakes;

namespace MauiDev.Tests;

public sealed class ProjectGraphTests
{
    public const string NuvynStyleCsproj =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFrameworks>net10.0-android;net11.0-android;net10.0-ios;net11.0-ios;net10.0-maccatalyst;net11.0-maccatalyst</TargetFrameworks>
            <TargetFrameworks Condition="$([MSBuild]::IsOSPlatform('linux'))">net10.0-android</TargetFrameworks>
            <TargetFrameworks Condition="$([MSBuild]::IsOSPlatform('windows'))">$(TargetFrameworks);net10.0-windows10.0.19041.0;net11.0-windows10.0.19041.0</TargetFrameworks>
            <UseMaui>true</UseMaui>
          </PropertyGroup>
        </Project>
        """;

    [Fact]
    public void ParseProject_unions_conditional_target_frameworks_and_drops_property_refs()
    {
        var root = Path.Combine(Path.GetTempPath(), "maui-dev-tfm-" + Guid.NewGuid().ToString("N"));
        var files = new FakeFileSystem();
        var path = Path.Combine(root, "App.csproj");
        files.AddFile(path, NuvynStyleCsproj);

        var project = ProjectGraph.ParseProject(files, path);

        Assert.Contains(project.TargetFrameworks, tfm => tfm.Equals("net10.0-android", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(project.TargetFrameworks, tfm => tfm.Equals("net10.0-ios", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(project.TargetFrameworks, tfm => tfm.Equals("net10.0-maccatalyst", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(project.TargetFrameworks, tfm => tfm.Contains("-windows", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(project.TargetFrameworks, tfm => tfm.Contains('$', StringComparison.Ordinal));
        Assert.True(project.HasAndroid);
        Assert.True(project.HasIos);
        Assert.True(project.HasMacCatalyst);
        Assert.True(project.HasWindows);
    }

    [Fact]
    public async Task Workload_skips_when_this_host_needs_no_platform_workload()
    {
        var root = Path.Combine(Path.GetTempPath(), "maui-dev-wl-skip-" + Guid.NewGuid().ToString("N"));
        var files = new FakeFileSystem();
        var process = new FakeProcessRunner();
        process.On("dotnet", "workload list", new ProcessResult { ExitCode = 0, StandardOutput = "wasm-tools\n", StandardError = string.Empty });
        files.AddFile(Path.Combine(root, "App.csproj"),
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>net10.0-windows10.0.19041.0</TargetFrameworks>
                <UseMaui>true</UseMaui>
              </PropertyGroup>
            </Project>
            """);

        var host = new FakeHostEnvironment { IsMacOs = true, IsLinux = false, IsWindows = false };
        var result = await new MauiWorkloadCheck().RunAsync(
            TestContextFactory.Create(root, files, process, host),
            CancellationToken.None);

        Assert.Equal(CheckStatus.Skip, result.Status);
    }

    [Fact]
    public async Task Workload_treats_maui_umbrella_as_installed()
    {
        var root = Path.Combine(Path.GetTempPath(), "maui-dev-wl-umbrella-" + Guid.NewGuid().ToString("N"));
        var files = new FakeFileSystem();
        var process = new FakeProcessRunner();
        process.On("dotnet", "workload list", new ProcessResult
        {
            ExitCode = 0,
            StandardOutput = "maui                 10.0.100\n",
            StandardError = string.Empty
        });
        files.AddFile(Path.Combine(root, "App.csproj"), TestContextFactory.GoodCsproj);

        var result = await new MauiWorkloadCheck().RunAsync(
            TestContextFactory.Create(root, files, process),
            CancellationToken.None);

        Assert.Equal(CheckStatus.Pass, result.Status);
    }

    [Fact]
    public async Task CocoaPods_skips_when_tree_has_no_apple_tfm()
    {
        var root = Path.Combine(Path.GetTempPath(), "maui-dev-pods-" + Guid.NewGuid().ToString("N"));
        var files = new FakeFileSystem();
        var process = new FakeProcessRunner();
        files.AddFile(Path.Combine(root, "App.csproj"),
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>net10.0-windows10.0.19041.0</TargetFrameworks>
                <UseMaui>true</UseMaui>
              </PropertyGroup>
            </Project>
            """);

        var host = new FakeHostEnvironment { IsMacOs = true, IsLinux = false };
        var result = await new CocoaPodsCheck().RunAsync(
            TestContextFactory.Create(root, files, process, host),
            CancellationToken.None);

        Assert.Equal(CheckStatus.Skip, result.Status);
    }
}
