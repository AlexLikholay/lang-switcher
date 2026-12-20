using System.Text;
using Microsoft.Win32;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// What Windows keeps in the user's registry of the tray icons it has seen, their tooltips among it (ADR-0046, ticket 087):
/// Windows 11's settings of each icon and Explorer's older icon streams, whose ROT13 leaves Cyrillic letters as they are.
/// </summary>
internal static class TrayIconMemory
{
    private static readonly string[] _keys =
    [
        @"Control Panel\NotifyIconSettings",
        @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\TrayNotify",
    ];

    /// <summary>The registry values that hold one of the words given: their names only, never their content.</summary>
    internal static List<string> Holding(params string[] words)
    {
        List<string> found = [];
        foreach (string path in _keys)
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(path);
            if (key is not null)
            {
                Search(key, words, found);
            }
        }

        return found;
    }

    private static void Search(RegistryKey key, string[] words, List<string> found)
    {
        foreach (string name in key.GetValueNames())
        {
            byte[] content = key.GetValue(name) switch
            {
                string text => Encoding.Unicode.GetBytes(text),
                byte[] bytes => bytes,
                _ => [],
            };
            if (words.Any(word => content.AsSpan().IndexOf(Encoding.Unicode.GetBytes(word)) >= 0))
            {
                found.Add($@"{key.Name}\{name}");
            }
        }

        foreach (string name in key.GetSubKeyNames())
        {
            using RegistryKey? child = key.OpenSubKey(name);
            if (child is not null)
            {
                Search(child, words, found);
            }
        }
    }
}
