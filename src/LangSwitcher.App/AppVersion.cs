using System.Reflection;

namespace LangSwitcher.App;

/// <summary>The app's version as the build stamps it (content-free; for the diagnostics log).</summary>
internal static class AppVersion
{
    /// <summary>The informational version, without the commit the SDK may append.</summary>
    internal static string Informational { get; } =
        (typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0").Split('+')[0];
}
