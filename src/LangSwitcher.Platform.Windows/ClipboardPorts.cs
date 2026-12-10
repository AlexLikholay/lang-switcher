namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The Windows clipboard as the bridge uses it (ticket 072). Created, used and disposed on the bridge's thread, which
/// reads its messages: Windows sends the clipboard's owner messages, and the bridge owns it after a restore.
/// </summary>
internal interface IClipboard : IDisposable
{
    /// <summary>The clipboard's sequence number: it changes with each change of its content.</summary>
    uint SequenceNumber();

    /// <summary>Opens the clipboard; <see langword="false"/> while another window has it open.</summary>
    bool TryOpen();

    /// <summary>Closes the clipboard opened by <see cref="TryOpen"/>.</summary>
    void Close();

    /// <summary>The formats it holds, in order (open).</summary>
    IReadOnlyList<uint> Formats();

    /// <summary>The name of a registered format; <see langword="null"/> for a standard one.</summary>
    string? FormatName(uint format);

    /// <summary>Whether its owner's window does not answer, so a format it renders late could hang the read.</summary>
    bool IsOwnerHung();

    /// <summary>The bytes of a format in global memory (open); <see langword="null"/> when they cannot be read.</summary>
    byte[]? ReadBytes(uint format);

    /// <summary>A copy of its enhanced metafile (open); 0 when there is none.</summary>
    nint CopyEnhancedMetafile();

    /// <summary>Deletes a metafile <see cref="CopyEnhancedMetafile"/> made.</summary>
    void DeleteEnhancedMetafile(nint metafile);

    /// <summary>Its Unicode text (open), up to the first null; <see langword="null"/> when it has none.</summary>
    string? ReadText();

    /// <summary>Empties it and writes every saved format (open); <see langword="false"/> when one could not be written.</summary>
    bool Write(ClipboardSnapshot snapshot);
}

/// <summary>The copy command and what it depends on (ticket 072); called on the bridge's thread.</summary>
internal interface ICopyCommand
{
    /// <summary>Whether a console has the focus: a classic console window or Windows Terminal.</summary>
    bool IsConsoleFocused();

    /// <summary>Whether Windows has Ctrl, Alt, Shift or Win down: the copy command would be another shortcut.</summary>
    bool IsModifierDown();

    /// <summary>Sends the copy command (Ctrl+Insert) to the foreground window as own input; <see langword="false"/> when Windows did not insert it whole.</summary>
    bool Send();
}

/// <summary>One saved clipboard format: its bytes, or a copy of its enhanced metafile.</summary>
/// <param name="Format">The clipboard format.</param>
/// <param name="Bytes">Its bytes for a format in global memory; <see langword="null"/> for the metafile.</param>
/// <param name="Metafile">The metafile's copy; 0 for a format in global memory.</param>
internal readonly record struct SavedFormat(uint Format, byte[]? Bytes, nint Metafile)
{
    /// <inheritdoc/>
    /// <remarks>Content-free: the format and the length only (ADR-0011).</remarks>
    public override string ToString() => $"SavedFormat {{ Format = {Format}, Length = {Bytes?.Length ?? 0} }}";
}

/// <summary>The user's clipboard as the bridge saved it (ticket 072): the formats to write back, in order. Never logged.</summary>
internal sealed class ClipboardSnapshot(IReadOnlyList<SavedFormat> formats)
{
    /// <summary>The formats to write back; Windows makes the synthesized ones again.</summary>
    internal IReadOnlyList<SavedFormat> Formats { get; } = formats;

    /// <inheritdoc/>
    /// <remarks>Content-free (ADR-0011).</remarks>
    public override string ToString() => $"ClipboardSnapshot {{ Formats = {Formats.Count} }}";
}

/// <summary>The bridge's times (ticket 072).</summary>
/// <param name="PollInterval">How often the clipboard's sequence number is read, and a locked clipboard tried again.</param>
/// <param name="LateWatch">
/// How long after the deadline a copy that came late is still watched for and the clipboard restored (decision of
/// 2026-12-10).
/// </param>
/// <param name="RestoreFor">How long a clipboard another window keeps open is tried again to restore it.</param>
internal readonly record struct ClipboardTimings(TimeSpan PollInterval, TimeSpan LateWatch, TimeSpan RestoreFor)
{
    /// <summary>The product's times: 1 ms, 500 ms, 500 ms.</summary>
    internal static ClipboardTimings Default => new(TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(500));
}
