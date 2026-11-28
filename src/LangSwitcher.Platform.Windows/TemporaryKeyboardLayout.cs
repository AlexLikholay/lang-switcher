using System.ComponentModel;
using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The layout of a KLID, loaded for a scope when it is not installed (LayoutMapDump and tests, never the product):
/// disposing unloads a layout this scope loaded and leaves an installed one alone. Loading neither activates the
/// layout nor changes the user's settings; the layout only joins the session's list until it is unloaded.
/// </summary>
internal sealed class TemporaryKeyboardLayout : IDisposable
{
    private bool _unloaded;

    private TemporaryKeyboardLayout(Hkl hkl, bool wasInstalled)
    {
        Hkl = hkl;
        WasInstalled = wasInstalled;
    }

    /// <summary>The layout: the keyboard under its own language.</summary>
    internal Hkl Hkl { get; }

    /// <summary>Whether the layout was installed before; then disposing leaves it installed.</summary>
    internal bool WasInstalled { get; }

    /// <summary>The keyboard of a KLID under its own language, loaded unless it is installed.</summary>
    /// <exception cref="ArgumentException"><paramref name="klid"/> is not the canonical KLID of a keyboard Windows has.</exception>
    internal static TemporaryKeyboardLayout Load(string klid)
    {
        if (!KeyboardLayoutIds.IsKlid(klid))
        {
            throw new ArgumentException($"A KLID is eight uppercase hexadecimal digits, not '{klid}'.", nameof(klid));
        }

        IReadOnlyList<Hkl> installed = Hkl.Installed();

        // Without KLF_SUBSTITUTE_OK: the user's substitutes (e.g. 00000422 → 00020422) must not apply.
        nint handle = NativeMethods.LoadKeyboardLayout(klid, NativeMethods.KlfNotTellShell);
        if (handle == 0)
        {
            throw new ArgumentException($"Windows could not load keyboard {klid}.", nameof(klid), new Win32Exception(Marshal.GetLastPInvokeError()));
        }

        var hkl = Hkl.FromHandle(handle);
        var layout = new TemporaryKeyboardLayout(hkl, installed.Contains(hkl));

        // For a KLID it does not have, Windows hands out its default layout instead of failing.
        if (hkl.LanguageId != KeyboardLayoutIds.OwnLanguageOf(klid)
            || KeyboardLayoutIds.KlidOf(hkl, KeyboardLayoutRegistry.VariantKlids()) != klid)
        {
            layout.Dispose();
            throw new ArgumentException($"Windows has no keyboard {klid}.", nameof(klid));
        }

        return layout;
    }

    /// <summary>Unloads the layout if this scope loaded it.</summary>
    public void Dispose()
    {
        if (WasInstalled || _unloaded)
        {
            return;
        }

        _unloaded = true;

        // Windows refuses while the layout is active somewhere; it then stays loaded until sign-out. Callers that must
        // leave the session as they found it compare the installed list afterwards (LayoutMapCapture, the tests).
        _ = NativeMethods.UnloadKeyboardLayout(Hkl.Handle);
    }
}
