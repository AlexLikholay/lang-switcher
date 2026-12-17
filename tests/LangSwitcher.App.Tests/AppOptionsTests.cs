namespace LangSwitcher.App.Tests;

/// <summary>The app's options and its command line (ticket 090; the test mode is the user's decision of 2026-12-17).</summary>
public sealed class AppOptionsTests
{
    [Fact]
    public void TheDefaults_AreTheProducts()
    {
        AppOptions options = AppOptions.Parse([]);

        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LangSwitcher"), options.DataDirectory);
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "packs"), options.PacksDirectory);
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json"), options.ThresholdsFile);
        Assert.Equal(AppOptions.RunKey, options.AutostartKey);
        Assert.Equal(AppOptions.ProductInstanceName, options.InstanceName);
        Assert.False(options.TestMode);
    }

    [Fact]
    public void TheThresholdsFile_IsCopiedNextToTheApp_AndValid()
    {
        Assert.False(LangSwitcher.Core.Thresholds.Parse(File.ReadAllText(AppOptions.Default.ThresholdsFile)).IsUnavailable);
    }

    [Fact]
    public void DataAndPacksDirectories_AreTakenFromTheCommandLine_AsFullPaths()
    {
        AppOptions options = AppOptions.Parse(["--data-dir", "data", "--packs-dir", @"C:\packs"]);

        Assert.Equal(Path.GetFullPath("data"), options.DataDirectory);
        Assert.Equal(@"C:\packs", options.PacksDirectory);
        Assert.Equal(AppOptions.RunKey, options.AutostartKey);
    }

    [Fact]
    public void TheTestMode_LeavesAutostartAlone_AndHasAMutexOfItsDataDirectory()
    {
        AppOptions first = AppOptions.Parse(["--test", "--data-dir", @"C:\a"]);
        AppOptions again = AppOptions.Parse(["--data-dir", @"c:\A", "--test"]);
        AppOptions other = AppOptions.Parse(["--test", "--data-dir", @"C:\b"]);

        Assert.True(first.TestMode);
        Assert.Null(first.AutostartKey);
        Assert.Equal(first.InstanceName, again.InstanceName);
        Assert.NotEqual(first.InstanceName, other.InstanceName);
        Assert.NotEqual(AppOptions.ProductInstanceName, first.InstanceName);
        Assert.StartsWith(@"Local\", first.InstanceName, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--data-dir")]
    [InlineData("--data-dir", "--test")]
    [InlineData("--test", "--test")]
    [InlineData("--packs-dir", " ")]
    public void AnArgumentItDoesNotUnderstand_IsRefused(params string[] args) =>
        Assert.Throws<ArgumentException>(() => AppOptions.Parse(args));
}
