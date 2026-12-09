namespace LangSwitcher.UserData;

/// <summary>
/// Content-free diagnostics of the user store (ticket 060), counted through <c>IDiagnosticsSink</c>: never a word, a key
/// or a path (ADR-0011). Each is fail-open: the store goes on, in memory if it must.
/// </summary>
public enum UserStoreDiagnostic
{
    /// <summary>The database was not a user database the store can read: it was set aside and the store started empty.</summary>
    DatabaseCorrupt,

    /// <summary>The database came from a newer version of the app: it was set aside and the store started empty.</summary>
    DatabaseFromNewerVersion,

    /// <summary>No database could be opened, created or set aside: the store works in memory only until the app restarts.</summary>
    DatabaseUnavailable,

    /// <summary>A record could not be written: it stays in memory, and is lost when the app stops.</summary>
    WriteFailed,
}
