namespace LangSwitcher.Core;

/// <summary>
/// Content-free diagnostics of the app profiles (ticket 031), counted through <c>IDiagnosticsSink</c>: never a process name
/// or a profile's text (ADR-0011).
/// </summary>
internal enum ProfileDiagnostic
{
    /// <summary>The user's profile overrides were not a valid profiles document: the built-in profiles are used alone.</summary>
    InvalidUserProfiles,
}
