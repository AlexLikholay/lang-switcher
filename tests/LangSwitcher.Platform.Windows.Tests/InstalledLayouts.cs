namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>What the tests read of the session's layout list (tickets 010, 013).</summary>
internal static class InstalledLayouts
{
    /// <summary>The first of the base keyboards (KLID 0000xxxx) that is not installed under its own language.</summary>
    internal static string FirstBaseKeyboardNotInstalled(params string[] klids)
    {
        IReadOnlyList<Hkl> installed = Hkl.Installed();
        return klids.First(klid =>
        {
            uint language = Convert.ToUInt32(klid[4..], 16);
            return !installed.Contains(new Hkl((language << 16) | language));
        });
    }
}
