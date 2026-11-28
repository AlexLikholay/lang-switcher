namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// The platform's report of the focus context at one moment (ARCHITECTURE §6). The default value is the most
/// restrictive snapshot: no identity, <see cref="PasswordStatus.Unknown"/>, not elevated, no capabilities. It stands
/// for a focus that is not classified yet.
/// </summary>
/// <param name="Id">The focus context; not the default value.</param>
/// <param name="ProcessName">
/// The OS's name of the focused application, used to resolve its app profile (on Windows the executable's file name,
/// e.g. <c>notepad.exe</c>; compared case-insensitively). Empty when it cannot be read.
/// </param>
/// <param name="PasswordStatus">Whether the focused input is a password field.</param>
/// <param name="IsElevated">Whether the foreground process runs at a higher integrity level than ours (engine state <c>Unsupported</c>, ADR-0010).</param>
/// <param name="CanReadText">Whether the text before the caret can be read, so that a correction can be verified.</param>
/// <param name="CanReadSelection">Whether the selection can be read.</param>
public readonly record struct FocusSnapshot(
    FocusContextId Id,
    string ProcessName,
    PasswordStatus PasswordStatus,
    bool IsElevated,
    bool CanReadText,
    bool CanReadSelection)
{
    private readonly string? _processName = ProcessName ?? throw new ArgumentNullException(nameof(ProcessName));

    /// <summary>The focus context; the default value only for a focus that is not classified yet.</summary>
    public FocusContextId Id { get; } = Id != default
        ? Id
        : throw new ArgumentException("A classified focus needs an identity; use the default snapshot for an unclassified one.", nameof(Id));

    /// <summary>The OS's name of the focused application; empty when unknown.</summary>
    public string ProcessName => _processName ?? string.Empty;

    /// <summary>Whether the focused input is a password field; <see cref="PasswordStatus.Unknown"/> by default.</summary>
    public PasswordStatus PasswordStatus { get; } = Enum.IsDefined(PasswordStatus)
        ? PasswordStatus
        : throw new ArgumentOutOfRangeException(nameof(PasswordStatus), PasswordStatus, "Undefined password status.");
}
