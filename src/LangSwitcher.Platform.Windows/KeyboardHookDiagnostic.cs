namespace LangSwitcher.Platform.Windows;

/// <summary>Content-free events of the keyboard hook, counted through <c>IDiagnosticsSink</c> (ADR-0011).</summary>
internal enum KeyboardHookDiagnostic
{
    /// <summary>
    /// Handling a key event failed. The key passed through unchanged, and the engine was told of foreign input,
    /// because it never saw the key (ADR-0016, ticket 011).
    /// </summary>
    CallbackFault,
}
