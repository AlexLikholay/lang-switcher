namespace LangSwitcher.Platform.Abstractions;

/// <summary>Whether the focused input is a password field (ADR-0024).</summary>
public enum PasswordStatus
{
    /// <summary>
    /// No positive evidence either way. Blocks automatic correction unless the app profile allows it. Also the
    /// default value, so that an unset status is the restrictive one.
    /// </summary>
    Unknown = 0,

    /// <summary>Positive evidence that the input is not a password field (e.g. UIA <c>IsPassword</c> is false on a resolved element).</summary>
    NotPassword,

    /// <summary>A password field: nothing is buffered, analysed or converted, not even manually (ADR-0010).</summary>
    Password,
}
