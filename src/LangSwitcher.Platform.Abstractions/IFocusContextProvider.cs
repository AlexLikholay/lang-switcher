namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// Reports the focus context: identity, password status, elevation and capabilities (ARCHITECTURE §6). Its OS queries
/// are time-boxed and never block the engine; a query that does not answer yields <see cref="PasswordStatus.Unknown"/>
/// and no capabilities.
/// </summary>
public interface IFocusContextProvider
{
    /// <summary>The latest snapshot; the default value until the focus is classified.</summary>
    FocusSnapshot Current { get; }

    /// <summary>A new snapshot was published (focus or foreground change, or a classification finished).</summary>
    event EventHandler<FocusSnapshot>? Changed;
}
