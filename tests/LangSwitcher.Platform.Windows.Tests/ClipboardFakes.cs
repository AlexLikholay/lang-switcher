using System.Diagnostics;
using System.Text;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// A clipboard in memory for the bridge's tests (ticket 072): formats in order with their bytes, a sequence number that
/// changes with each change, and a lock another window may hold for a while. Thread-safe: the "application" changes it
/// from a timer.
/// </summary>
internal sealed class FakeClipboard : IClipboard
{
    internal const uint Html = 0xC0F0;
    internal const uint PrivateHandle = 0x0200;
    internal const uint Text = ClipboardFormats.UnicodeText;

    private readonly Lock _lock = new();
    private List<(uint Format, byte[] Bytes)> _formats = [];
    private uint _sequence = 1;
    private long _lockedUntil;
    private int _writes;
    private bool _open;

    /// <summary>How often the clipboard was written to restore it.</summary>
    internal int Writes => Volatile.Read(ref _writes);

    /// <summary>Whether its owner's window does not answer.</summary>
    internal bool OwnerHung { get; set; }

    /// <summary>Whether <see cref="Formats"/> throws, as a fault would.</summary>
    internal bool Faulty { get; set; }

    /// <summary>The formats it holds now, with their bytes.</summary>
    internal (uint Format, byte[] Bytes)[] Content
    {
        get
        {
            lock (_lock)
            {
                return [.. _formats];
            }
        }
    }

    /// <summary>Text, HTML and a bitmap: what a browser's copy of a picture with its caption holds.</summary>
    internal static (uint, byte[])[] TextHtmlAndBitmap =>
    [
        (Text, TextBytes("the user's own text")),
        (Html, Encoding.UTF8.GetBytes("Version:0.9\r\n<b>the user's own text</b>")),
        (ClipboardFormats.Dib, [40, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 32, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 0, 0, 255]),
    ];

    internal static byte[] TextBytes(string text) => Encoding.Unicode.GetBytes(text + "\0");

    /// <summary>What an application's copy does: the content is replaced and the sequence number changes.</summary>
    internal void Change(params (uint Format, byte[] Bytes)[] content)
    {
        lock (_lock)
        {
            _formats = [.. content];
            _sequence++;
        }
    }

    /// <summary>Another window keeps the clipboard open for <paramref name="duration"/>.</summary>
    internal void LockFor(TimeSpan duration) =>
        Volatile.Write(ref _lockedUntil, Stopwatch.GetTimestamp() + (long)(duration.TotalSeconds * Stopwatch.Frequency));

    public uint SequenceNumber()
    {
        lock (_lock)
        {
            return _sequence;
        }
    }

    public bool TryOpen()
    {
        if (Stopwatch.GetTimestamp() < Volatile.Read(ref _lockedUntil))
        {
            return false;
        }

        Misuse(_open, "opened twice");
        _open = true;
        return true;
    }

    public void Close()
    {
        Misuse(!_open, "closed but not open");
        _open = false;
    }

    public IReadOnlyList<uint> Formats()
    {
        AssertOpen();
        if (Faulty)
        {
            throw new InvalidOperationException("A faulty clipboard.");
        }

        lock (_lock)
        {
            return [.. _formats.Select(entry => entry.Format)];
        }
    }

    public bool IsOwnerHung() => OwnerHung;

    /// <summary>The registered formats' names; a format not named here has none.</summary>
    internal Dictionary<uint, string> Names { get; } = [];

    public string? FormatName(uint format) => Names.GetValueOrDefault(format);

    public byte[]? ReadBytes(uint format)
    {
        AssertOpen();
        lock (_lock)
        {
            byte[]? bytes = _formats.FirstOrDefault(entry => entry.Format == format).Bytes;
            return bytes is { Length: 0 } ? null : bytes?.ToArray();
        }
    }

    public nint CopyEnhancedMetafile() => 0;

    public void DeleteEnhancedMetafile(nint metafile)
    {
    }

    public string? ReadText()
    {
        byte[]? bytes = ReadBytes(Text);
        return bytes is null ? null : Encoding.Unicode.GetString(bytes).Split('\0')[0];
    }

    public bool Write(ClipboardSnapshot snapshot)
    {
        AssertOpen();
        _ = Interlocked.Increment(ref _writes);
        Change([.. snapshot.Formats.Select(saved => (saved.Format, saved.Bytes!.ToArray()))]);
        return true;
    }

    public void Dispose()
    {
    }

    /// <summary>
    /// What the bridge did wrong with the clipboard: recorded, not thrown, as the bridge catches every fault on its
    /// thread.
    /// </summary>
    internal List<string> Misuses { get; } = [];

    private void AssertOpen() => Misuse(!_open, "used while it was not open");

    private void Misuse(bool happened, string what)
    {
        if (happened)
        {
            lock (Misuses)
            {
                Misuses.Add(what);
            }
        }
    }
}

/// <summary>The copy command for the bridge's tests (ticket 072): what the application does when it gets the copy command.</summary>
internal sealed class FakeCopyCommand : IDisposable
{
    private readonly ManualResetEventSlim _disposed = new();
    private int _sends;
    private long _sentAt;
    private long _copiedAt;

    internal bool ConsoleFocused { get; set; }

    internal bool ModifierDown { get; set; }

    internal bool Inserted { get; set; } = true;

    /// <summary>What the application does with the copy command, run after <see cref="Delay"/> on a thread of its own; nothing when null.</summary>
    internal Action? OnCopy { get; set; }

    internal TimeSpan Delay { get; set; } = TimeSpan.FromMilliseconds(5);

    internal int Sends => Volatile.Read(ref _sends);

    /// <summary>When the last copy command was sent (<see cref="Stopwatch"/> timestamp; 0 for none).</summary>
    internal long SentAt => Volatile.Read(ref _sentAt);

    /// <summary>When the application last did what the copy command asks (<see cref="Stopwatch"/> timestamp; 0 for never).</summary>
    internal long CopiedAt => Volatile.Read(ref _copiedAt);

    internal ICopyCommand Command => new Port(this);

    /// <summary>The application copies <paramref name="text"/> after <paramref name="delay"/>.</summary>
    internal void CopiesAfter(TimeSpan delay, FakeClipboard clipboard, string text)
    {
        Delay = delay;
        OnCopy = () => clipboard.Change((FakeClipboard.Text, FakeClipboard.TextBytes(text)));
    }

    public void Dispose() => _disposed.Set();

    private bool Send()
    {
        _ = Interlocked.Increment(ref _sends);
        Volatile.Write(ref _sentAt, Stopwatch.GetTimestamp());
        if (Inserted && OnCopy is { } copy)
        {
            // A thread of the application's own, as another process has: on a timer, run by the thread pool that the tests
            // beside it share, the copy had not run 91 ms after the copy command, asked after 5 ms (ticket 008).
            TimeSpan delay = Delay;
            var application = new Thread(() =>
            {
                if (!_disposed.Wait(delay))
                {
                    Volatile.Write(ref _copiedAt, Stopwatch.GetTimestamp());
                    copy();
                }
            })
            {
                IsBackground = true,
                Name = "Fake application's copy",
                Priority = ThreadPriority.AboveNormal,
            };
            application.Start();
        }

        return Inserted;
    }

    private sealed class Port(FakeCopyCommand owner) : ICopyCommand
    {
        public bool IsConsoleFocused() => owner.ConsoleFocused;

        public bool IsModifierDown() => owner.ModifierDown;

        public bool Send() => owner.Send();
    }
}
