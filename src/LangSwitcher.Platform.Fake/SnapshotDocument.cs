using System.Text.Json.Serialization;

namespace LangSwitcher.Platform.Fake;

/// <summary>The JSON document of a <see cref="LayoutMapSnapshot"/> (format 1, data/layouts/README.md).</summary>
internal sealed class SnapshotDocument
{
    public required int Format { get; init; }

    public required string Klid { get; init; }

    public required string Language { get; init; }

    public required string Name { get; init; }

    public required string WindowsBuild { get; init; }

    public required IReadOnlyList<SnapshotEntry> Entries { get; init; }
}

/// <summary>One <see cref="Abstractions.LayoutMapEntry"/> of a snapshot; <c>deadKey</c> is written only when true.</summary>
internal sealed class SnapshotEntry
{
    public required string ScanCode { get; init; }

    public required string Modifiers { get; init; }

    public required string Text { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool DeadKey { get; init; }
}

/// <summary>Source-generated serialization of <see cref="SnapshotDocument"/> (the product assemblies are trimmable, ADR-0020).</summary>
[JsonSerializable(typeof(SnapshotDocument))]
internal sealed partial class SnapshotJsonContext : JsonSerializerContext;
