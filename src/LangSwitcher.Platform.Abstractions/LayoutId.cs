namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// Opaque, OS-neutral identity of an installed keyboard layout (on Windows the platform adapter derives it from the
/// layout, e.g. its KLID). Compared ordinally. The default value identifies no layout.
/// </summary>
public readonly record struct LayoutId
{
    private readonly string? _value;

    /// <summary>Creates a layout identity.</summary>
    /// <param name="value">The platform's identifier of the layout; not empty.</param>
    /// <exception cref="ArgumentException"><paramref name="value"/> is null, empty or white space.</exception>
    public LayoutId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        _value = value;
    }

    /// <summary>The platform's identifier of the layout; empty for the default value.</summary>
    public string Value => _value ?? string.Empty;

    /// <summary>The <see cref="Value"/>.</summary>
    /// <returns>The identifier.</returns>
    public override string ToString() => Value;
}
