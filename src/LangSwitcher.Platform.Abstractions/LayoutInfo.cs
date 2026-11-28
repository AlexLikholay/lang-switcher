namespace LangSwitcher.Platform.Abstractions;

/// <summary>An installed keyboard layout as the engine sees it: identity, language and layout map.</summary>
public sealed class LayoutInfo
{
    /// <summary>Describes an installed layout.</summary>
    /// <param name="id">The layout's identity; not the default value.</param>
    /// <param name="language">The BCP-47 language of the layout that selects its language pack, e.g. <c>en</c>, <c>ru</c>, <c>uk</c>.</param>
    /// <param name="map">The layout map.</param>
    /// <exception cref="ArgumentException"><paramref name="id"/> is the default value, or <paramref name="language"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
    public LayoutInfo(LayoutId id, string language, LayoutMap map)
    {
        if (id == default)
        {
            throw new ArgumentException("An installed layout needs an identity.", nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentNullException.ThrowIfNull(map);
        Id = id;
        Language = language;
        Map = map;
    }

    /// <summary>The layout's identity.</summary>
    public LayoutId Id { get; }

    /// <summary>The BCP-47 language of the layout that selects its language pack, e.g. <c>en</c>, <c>ru</c>, <c>uk</c>.</summary>
    public string Language { get; }

    /// <summary>What every key of the layout produces.</summary>
    public LayoutMap Map { get; }
}
