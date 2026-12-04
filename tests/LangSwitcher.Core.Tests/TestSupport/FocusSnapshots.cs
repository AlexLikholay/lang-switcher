using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>Focus snapshots of the tests (CONTEXT: focus snapshot). The default snapshot stands for a focus that is not classified.</summary>
internal static class FocusSnapshots
{
    /// <summary>A text field that is no password field (positive evidence), whose text and selection can be read.</summary>
    internal static FocusSnapshot TextField { get; } = Field("editor", PasswordStatus.NotPassword);

    /// <summary>Another such field, in another focus context.</summary>
    internal static FocusSnapshot OtherTextField { get; } = Field("other editor", PasswordStatus.NotPassword);

    /// <summary>
    /// A text field that is no password field, in another focus context, whose text cannot be read: a correction there
    /// cannot be verified (ticket 024: the unverified path).
    /// </summary>
    internal static FocusSnapshot UnreadableTextField { get; } = Field("unreadable editor", PasswordStatus.NotPassword) with { CanReadText = false };

    /// <summary>A password field.</summary>
    internal static FocusSnapshot PasswordField { get; } = Field("password", PasswordStatus.Password);

    /// <summary>A field without positive evidence either way (ADR-0024).</summary>
    internal static FocusSnapshot UnknownField { get; } = Field("unknown", PasswordStatus.Unknown);

    /// <summary>A text field that is no password field, in an application of its own, in a focus context named after it (ticket 031).</summary>
    /// <param name="process">The application's process name.</param>
    internal static FocusSnapshot FieldOf(string process) =>
        new(new FocusContextId("field of " + process), process, PasswordStatus.NotPassword, IsElevated: false, CanReadText: true, CanReadSelection: true);

    /// <summary>A classified field.</summary>
    /// <param name="id">The focus context's identifier.</param>
    /// <param name="passwordStatus">Whether it is a password field.</param>
    internal static FocusSnapshot Field(string id, PasswordStatus passwordStatus) =>
        new(new FocusContextId(id), "editor.exe", passwordStatus, IsElevated: false, CanReadText: true, CanReadSelection: true);
}
