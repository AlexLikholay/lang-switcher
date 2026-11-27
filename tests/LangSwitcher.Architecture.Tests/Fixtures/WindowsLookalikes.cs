// Stand-in for a Windows-only type used by the rule 8 fixture. WinRT projections and CsWin32-generated types live in
// Windows.* namespaces, which a net10.0 assembly cannot reference; only the namespace matters to the rule.
namespace Windows.Win32.Foundation;

public readonly struct HWND
{
}
