namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The Windows clipboard (ticket 072), opened by a message-only window of the bridge's thread: the clipboard belongs to it
/// after a restore, and Windows sends it the owner's messages, which that thread reads.
/// </summary>
internal sealed unsafe class Win32Clipboard : IClipboard
{
    private readonly nint _window;

    /// <exception cref="InvalidOperationException">The window could not be created.</exception>
    internal Win32Clipboard()
    {
        _window = NativeMethods.CreateWindowEx(
            0, "STATIC", null, 0, 0, 0, 0, 0, NativeMethods.MessageOnlyParent, 0, NativeMethods.GetModuleHandle(null), 0);
        if (_window == 0)
        {
            throw new InvalidOperationException("The clipboard bridge's window could not be created.");
        }
    }

    public uint SequenceNumber() => NativeMethods.GetClipboardSequenceNumber();

    public bool TryOpen() => NativeMethods.OpenClipboard(_window);

    public void Close() => _ = NativeMethods.CloseClipboard();

    public IReadOnlyList<uint> Formats()
    {
        List<uint> formats = [];
        for (uint format = NativeMethods.EnumClipboardFormats(0); format != 0; format = NativeMethods.EnumClipboardFormats(format))
        {
            formats.Add(format);
        }

        return formats;
    }

    public string? FormatName(uint format)
    {
        char* name = stackalloc char[256];
        int length = NativeMethods.GetClipboardFormatName(format, name, 256);
        return length > 0 ? new string(name, 0, length) : null;
    }

    public bool IsOwnerHung() => NativeMethods.GetClipboardOwner() is not 0 and var owner && NativeMethods.IsHungAppWindow(owner);

    /// <remarks>Its owner renders a format it put there late while this reads it (delayed rendering).</remarks>
    public byte[]? ReadBytes(uint format)
    {
        nint data = NativeMethods.GetClipboardData(format);
        if (data == 0)
        {
            return null;
        }

        nuint size = NativeMethods.GlobalSize(data);
        void* bytes = size == 0 ? null : (void*)NativeMethods.GlobalLock(data);
        if (bytes is null)
        {
            return null;
        }

        try
        {
            return new ReadOnlySpan<byte>(bytes, checked((int)size)).ToArray();
        }
        finally
        {
            _ = NativeMethods.GlobalUnlock(data);
        }
    }

    public nint CopyEnhancedMetafile() =>
        NativeMethods.GetClipboardData(ClipboardFormats.EnhancedMetafile) is not 0 and var metafile ? NativeMethods.CopyEnhMetaFile(metafile, null) : 0;

    public void DeleteEnhancedMetafile(nint metafile) => _ = NativeMethods.DeleteEnhMetaFile(metafile);

    public string? ReadText()
    {
        byte[]? bytes = ReadBytes(ClipboardFormats.UnicodeText);
        if (bytes is null)
        {
            return null;
        }

        ReadOnlySpan<char> text = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, char>(bytes);
        int end = text.IndexOf('\0');
        return new string(end < 0 ? text : text[..end]);
    }

    /// <remarks>Windows owns each allocation once <c>SetClipboardData</c> took it; one it refused is freed here.</remarks>
    public bool Write(ClipboardSnapshot snapshot)
    {
        if (!NativeMethods.EmptyClipboard())
        {
            return false;
        }

        bool written = true;
        foreach (SavedFormat saved in snapshot.Formats)
        {
            written &= saved.Bytes is { } bytes ? WriteBytes(saved.Format, bytes) : WriteMetafile(saved.Metafile);
        }

        return written;
    }

    public void Dispose() => _ = NativeMethods.DestroyWindow(_window);

    private static bool WriteBytes(uint format, byte[] bytes)
    {
        nint data = NativeMethods.GlobalAlloc(NativeMethods.GlobalMoveable, (nuint)bytes.Length);
        void* target = data == 0 ? null : (void*)NativeMethods.GlobalLock(data);
        if (target is null)
        {
            _ = data != 0 && NativeMethods.GlobalFree(data) == 0;
            return false;
        }

        bytes.CopyTo(new Span<byte>(target, bytes.Length));
        _ = NativeMethods.GlobalUnlock(data);
        if (NativeMethods.SetClipboardData(format, data) == 0)
        {
            _ = NativeMethods.GlobalFree(data);
            return false;
        }

        return true;
    }

    private static bool WriteMetafile(nint metafile)
    {
        nint copy = NativeMethods.CopyEnhMetaFile(metafile, null);
        if (copy == 0)
        {
            return false;
        }

        if (NativeMethods.SetClipboardData(ClipboardFormats.EnhancedMetafile, copy) == 0)
        {
            _ = NativeMethods.DeleteEnhMetaFile(copy);
            return false;
        }

        return true;
    }
}
