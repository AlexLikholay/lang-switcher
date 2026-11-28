namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// Opaque, OS-neutral identity of a focus context: the window plus the focused UI element where available, the window
/// alone otherwise (ARCHITECTURE §6). Context history is keyed by it. Compared ordinally. The default value
/// identifies no focus.
/// </summary>
public readonly record struct FocusContextId
{
    private readonly string? _value;

    /// <summary>Creates a focus-context identity.</summary>
    /// <param name="value">The platform's identifier of the focus context; not empty.</param>
    /// <exception cref="ArgumentException"><paramref name="value"/> is null, empty or white space.</exception>
    public FocusContextId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        _value = value;
    }

    /// <summary>The platform's identifier of the focus context; empty for the default value.</summary>
    public string Value => _value ?? string.Empty;

    /// <summary>The <see cref="Value"/>.</summary>
    /// <returns>The identifier.</returns>
    public override string ToString() => Value;
}
