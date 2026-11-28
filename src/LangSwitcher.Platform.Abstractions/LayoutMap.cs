using System.Collections.Frozen;

namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// The table <c>(scan code, modifier state) → character(s)</c> of one layout (ADR-0003). Built by the platform from
/// the OS at runtime, never hard-coded; tests and tools build it from layout-map snapshots (ADR-0020). Immutable and
/// safe to read from any thread.
/// </summary>
public sealed class LayoutMap
{
    /// <summary>The modifiers that take part in a lookup: Shift, AltGr and Caps Lock (ARCHITECTURE §5.2).</summary>
    public const ModifierState RenderingModifiers = ModifierState.Shift | ModifierState.AltGr | ModifierState.CapsLock;

    private readonly FrozenDictionary<(ScanCode Code, ModifierState Modifiers), LayoutMapEntry> _byKey;

    /// <summary>Creates a map from its entries.</summary>
    /// <param name="entries">One entry per key and modifier state that produces something; any order.</param>
    /// <exception cref="ArgumentException">
    /// An entry has no text or a modifier outside <see cref="RenderingModifiers"/>, or two entries share a key and
    /// modifier state.
    /// </exception>
    public LayoutMap(IEnumerable<LayoutMapEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var byKey = new Dictionary<(ScanCode Code, ModifierState Modifiers), LayoutMapEntry>();
        foreach (LayoutMapEntry entry in entries)
        {
            if (string.IsNullOrEmpty(entry.Text))
            {
                throw new ArgumentException($"The entry for {entry.Code} with {entry.Modifiers} has no text.", nameof(entries));
            }

            if ((entry.Modifiers & ~RenderingModifiers) != 0)
            {
                throw new ArgumentException(
                    $"The entry for {entry.Code} has modifiers {entry.Modifiers}; only {RenderingModifiers} take part in a lookup.",
                    nameof(entries));
            }

            if (!byKey.TryAdd((entry.Code, entry.Modifiers), entry))
            {
                throw new ArgumentException($"Two entries for {entry.Code} with {entry.Modifiers}.", nameof(entries));
            }
        }

        _byKey = byKey.ToFrozenDictionary();
        Entries = [.. byKey.Values.OrderBy(e => e.Code.Value).ThenBy(e => e.Modifiers)];
    }

    /// <summary>Every entry, ordered by scan code (<see cref="ScanCode.Value"/>) and then by modifier state.</summary>
    public IReadOnlyList<LayoutMapEntry> Entries { get; }

    /// <summary>What a key produces in a modifier state.</summary>
    /// <param name="code">The key.</param>
    /// <param name="modifiers">
    /// The modifier state of the keystroke. With Ctrl, Alt or Win held the key renders nothing (the keystroke is a
    /// shortcut, not text).
    /// </param>
    /// <returns>The entry, which may be a dead key; <see langword="null"/> when the key produces nothing in that state.</returns>
    public LayoutMapEntry? Lookup(ScanCode code, ModifierState modifiers) =>
        _byKey.TryGetValue((code, modifiers), out LayoutMapEntry entry) ? entry : null;
}
