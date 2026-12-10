using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The real clipboard for the bridge's desktop tests (ticket 072): sets and reads formats, and saves the user's clipboard
/// before a test and writes it back after, as the bridge does. Every call opens and closes the clipboard on the calling
/// thread, with a window of its own.
/// </summary>
internal static partial class TestClipboard
{
    /// <summary>The registered format of HTML on the clipboard.</summary>
    internal static uint Html { get; } = RegisterClipboardFormat("HTML Format");

    /// <summary>Text, HTML and a bitmap (a 1×1 DIB): what a browser's copy of a picture with its caption holds.</summary>
    internal static (uint Format, byte[] Bytes)[] TextHtmlAndBitmap =>
    [
        (ClipboardFormats.UnicodeText, Encoding.Unicode.GetBytes("the user's own text\0")),
        (Html, Encoding.UTF8.GetBytes("Version:0.9\r\nStartHTML:0000000000\r\n<b>the user's own text</b>\0")),
        (ClipboardFormats.Dib, [40, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 32, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 0, 0, 255]),
    ];

    /// <summary>Puts <paramref name="formats"/> on the clipboard, and nothing else.</summary>
    internal static void Set((uint Format, byte[] Bytes)[] formats) =>
        Use(clipboard => Assert.True(clipboard.Write(new ClipboardSnapshot([.. formats.Select(entry => new SavedFormat(entry.Format, entry.Bytes, 0))])), "The clipboard was not set."));

    /// <summary>The formats the clipboard lists, synthesized ones included.</summary>
    internal static uint[] Formats() => Use(clipboard => clipboard.Formats().ToArray());

    /// <summary>The bytes of <paramref name="format"/>, a format in global memory only; <see langword="null"/> without it.</summary>
    internal static byte[]? Read(uint format) => Use(clipboard => clipboard.ReadBytes(format));

    internal static uint SequenceNumber() => GetClipboardSequenceNumber();

    /// <summary>The name of a registered format; <see langword="null"/> for a standard one.</summary>
    internal static string? Name(uint format) => Use(clipboard => clipboard.FormatName(format));

    /// <summary>Saves the user's clipboard; dispose the result to write it back (best effort: a format that cannot be saved is lost).</summary>
    internal static IDisposable KeepTheUsersClipboard()
    {
        ClipboardSnapshot saved = Use(clipboard =>
        {
            IReadOnlyList<uint> formats = clipboard.Formats();
            return new ClipboardSnapshot([.. formats
                .Where(format => ClipboardFormats.KindOf(format, formats, clipboard.FormatName(format)) == ClipboardFormatKind.Bytes)
                .Select(format => (format, bytes: clipboard.ReadBytes(format)))
                .Where(entry => entry.bytes is not null)
                .Select(entry => new SavedFormat(entry.format, entry.bytes, 0))]);
        });
        return new Restore(saved);
    }

    private static T Use<T>(Func<Win32Clipboard, T> use)
    {
        using var clipboard = new Win32Clipboard();
        Assert.True(SpinWait.SpinUntil(clipboard.TryOpen, TimeSpan.FromSeconds(5)), "The clipboard could not be opened.");
        try
        {
            return use(clipboard);
        }
        finally
        {
            clipboard.Close();
        }
    }

    private static void Use(Action<Win32Clipboard> use) => _ = Use(clipboard =>
    {
        use(clipboard);
        return 0;
    });

    [LibraryImport("user32.dll", EntryPoint = "RegisterClipboardFormatW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterClipboardFormat(string lpszFormat);

    [LibraryImport("user32.dll")]
    private static partial uint GetClipboardSequenceNumber();

    private sealed class Restore(ClipboardSnapshot saved) : IDisposable
    {
        public void Dispose() => Use(clipboard => _ = clipboard.Write(saved));
    }
}

/// <summary>Another process that keeps the clipboard open (ticket 072): Windows PowerShell, which every Windows has.</summary>
internal sealed class ClipboardLockingProcess : IDisposable
{
    private readonly Process _process;

    /// <summary>Starts the process and returns once it holds the clipboard open, for <paramref name="duration"/>.</summary>
    internal ClipboardLockingProcess(TimeSpan duration)
    {
        string script =
            "Add-Type -Namespace LangSwitcherTests -Name Clipboard -MemberDefinition '"
            + "[DllImport(\"user32.dll\")] public static extern bool OpenClipboard(System.IntPtr owner); "
            + "[DllImport(\"user32.dll\")] public static extern bool CloseClipboard();'; "
            + "if ([LangSwitcherTests.Clipboard]::OpenClipboard([IntPtr]::Zero)) { [Console]::Out.WriteLine('locked'); [Console]::Out.Flush(); "
            + $"Start-Sleep -Milliseconds {(int)duration.TotalMilliseconds}; [void][LangSwitcherTests.Clipboard]::CloseClipboard() }} else {{ 'failed' }}";
        _process = Process.Start(new ProcessStartInfo("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", script])
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        })!;
        string? line = _process.StandardOutput.ReadLine();
        if (line != "locked")
        {
            Dispose();
            throw new InvalidOperationException($"The other process did not lock the clipboard: {line}.");
        }
    }

    public void Dispose()
    {
        if (!_process.WaitForExit(TimeSpan.FromSeconds(10)))
        {
            _process.Kill();
        }

        _process.Dispose();
    }
}
