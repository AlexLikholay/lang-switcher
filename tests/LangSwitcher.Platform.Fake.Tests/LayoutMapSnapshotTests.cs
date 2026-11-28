using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>The layout-map snapshot format of ticket 010: writer, reader and files.</summary>
public sealed class LayoutMapSnapshotTests
{
    private static readonly ScanCode _q = new(0x10, IsExtended: false);
    private static readonly ScanCode _equals = new(0x0D, IsExtended: false);
    private static readonly ScanCode _apostrophe = new(0x28, IsExtended: false);
    private static readonly ScanCode _backslash = new(0x2B, IsExtended: false);
    private static readonly ScanCode _numpadDivide = new(0x35, IsExtended: true);

    /// <summary>The document <see cref="Small"/> writes: the format as data/layouts/README.md describes it.</summary>
    private const string SmallJson = """
        {
          "format": 1,
          "klid": "00000419",
          "language": "ru",
          "name": "Russian",
          "windowsBuild": "10.0.26300.9974",
          "entries": [
            {
              "scanCode": "0x000D",
              "modifiers": "AltGr",
              "text": "´",
              "deadKey": true
            },
            {
              "scanCode": "0x0010",
              "modifiers": "None",
              "text": "й"
            },
            {
              "scanCode": "0x0010",
              "modifiers": "Shift, CapsLock",
              "text": "й"
            }
          ]
        }

        """;

    private static LayoutMap EmptyMap { get; } = new([]);

    public static TheoryData<string> MalformedDocuments { get; } =
    [
        "",
        "not json",
        Mutated("\"format\": 1", "\"format\": 2"),
        Mutated("  \"klid\": \"00000419\",\n", ""),
        Mutated("\"format\": 1,", "\"format\": 1,\n  \"comment\": \"unknown property\","),
        Mutated("\"klid\": \"00000419\"", "\"klid\": \"419\""),
        Mutated("\"klid\": \"00000419\"", "\"klid\": \"0000041a\""),
        Mutated("\"language\": \"ru\"", "\"language\": \"\""),
        Mutated("\"name\": \"Russian\"", "\"name\": null"),
        Mutated("\"0x0010\"", "\"0x10\""),
        Mutated("\"0x000D\"", "\"0x000d\""),
        Mutated("\"0x000D\"", "\"0xE10D\""),
        Mutated("\"Shift, CapsLock\"", "\"CapsLock, Shift\""),
        Mutated("\"AltGr\"", "\"8\""),
        Mutated("\"AltGr\"", "\"Ctrl\""),
        Mutated("\"Shift, CapsLock\"", "\"None\""),
        Mutated("\"text\": \"´\"", "\"text\": \"\""),
        Mutated("\"text\": \"´\"", "\"text\": null"),
        Mutated("\"deadKey\": true", "\"deadKey\": \"yes\""),
    ];

    [Fact]
    public void ToJson_WritesTheDocumentedFormat() =>
        Assert.Equal(SmallJson.ReplaceLineEndings("\n"), Small().ToJson());

    [Fact]
    public void Parse_ReadsTheDocumentedFormat()
    {
        LayoutMapSnapshot snapshot = LayoutMapSnapshot.Parse(SmallJson);

        Assert.Equal("00000419", snapshot.Klid);
        Assert.Equal("ru", snapshot.Language);
        Assert.Equal("Russian", snapshot.Name);
        Assert.Equal("10.0.26300.9974", snapshot.WindowsBuild);
        Assert.Equal(Small().Map.Entries, snapshot.Map.Entries);
    }

    [Fact]
    public void ParseOfToJson_ReturnsAnEqualSnapshot()
    {
        var original = new LayoutMapSnapshot(
            "00020422",
            "uk",
            "Ukrainian (Enhanced)",
            "10.0.26300.9974",
            new LayoutMap(
            [
                new LayoutMapEntry(_q, ModifierState.Shift | ModifierState.AltGr | ModifierState.CapsLock, "Й", IsDeadKey: false),
                new LayoutMapEntry(_apostrophe, ModifierState.None, "'", IsDeadKey: false),
                new LayoutMapEntry(_apostrophe, ModifierState.Shift, "\"", IsDeadKey: true),
                new LayoutMapEntry(_backslash, ModifierState.None, "\\", IsDeadKey: false),
                new LayoutMapEntry(_backslash, ModifierState.AltGr, "ab", IsDeadKey: false),
                new LayoutMapEntry(_backslash, ModifierState.Shift | ModifierState.AltGr, "\U0001D49C", IsDeadKey: false),
                new LayoutMapEntry(_numpadDivide, ModifierState.None, "/", IsDeadKey: false),
            ]));

        LayoutMapSnapshot copy = LayoutMapSnapshot.Parse(original.ToJson());

        Assert.Equal(original.Klid, copy.Klid);
        Assert.Equal(original.Language, copy.Language);
        Assert.Equal(original.Name, copy.Name);
        Assert.Equal(original.WindowsBuild, copy.WindowsBuild);
        Assert.Equal(original.Map.Entries, copy.Map.Entries);
    }

    [Fact]
    public void ToJson_DoesNotDependOnTheOrderOfTheEntries()
    {
        LayoutMapSnapshot reversed = new(
            "00000419", "ru", "Russian", "10.0.26300.9974", new LayoutMap(Small().Map.Entries.Reverse()));

        Assert.Equal(Small().ToJson(), reversed.ToJson());
    }

    [Theory]
    [MemberData(nameof(MalformedDocuments))]
    public void Parse_RejectsAMalformedDocument(string json) =>
        Assert.Throws<InvalidDataException>(() => LayoutMapSnapshot.Parse(json));

    [Fact]
    public void Parse_RejectsNull() => Assert.Throws<ArgumentNullException>(() => LayoutMapSnapshot.Parse(null!));

    [Theory]
    [InlineData("")]
    [InlineData("419")]
    [InlineData("000004190")]
    [InlineData("0000041a")]
    [InlineData("0000041G")]
    public void Constructor_RejectsAMalformedKlid(string klid) =>
        Assert.Throws<ArgumentException>(() => new LayoutMapSnapshot(klid, "ru", "Russian", "10.0.26300.9974", EmptyMap));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_RejectsAMissingLanguageNameOrWindowsBuild(string? value)
    {
        Assert.ThrowsAny<ArgumentException>(() => new LayoutMapSnapshot("00000419", value!, "Russian", "10.0.26300.9974", EmptyMap));
        Assert.ThrowsAny<ArgumentException>(() => new LayoutMapSnapshot("00000419", "ru", value!, "10.0.26300.9974", EmptyMap));
        Assert.ThrowsAny<ArgumentException>(() => new LayoutMapSnapshot("00000419", "ru", "Russian", value!, EmptyMap));
    }

    [Fact]
    public void Constructor_RejectsAMissingMap() =>
        Assert.Throws<ArgumentNullException>(() => new LayoutMapSnapshot("00000419", "ru", "Russian", "10.0.26300.9974", null!));

    [Fact]
    public void ToLayoutInfo_UsesTheKlidAsTheLayoutId()
    {
        LayoutMapSnapshot snapshot = Small();

        LayoutInfo layout = snapshot.ToLayoutInfo();

        Assert.Equal(new LayoutId("00000419"), layout.Id);
        Assert.Equal("ru", layout.Language);
        Assert.Same(snapshot.Map, layout.Map);
    }

    [Fact]
    public void SaveThenLoad_UsesAFileNamedAfterTheKlid()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("LayoutMapSnapshotTests");
        try
        {
            string path = Small().Save(directory.FullName);
            LayoutMapSnapshot loaded = LayoutMapSnapshot.Load(directory.FullName, "00000419");

            Assert.Equal(Path.Combine(directory.FullName, "00000419.json"), path);
            Assert.Equal(Small().ToJson(), File.ReadAllText(path));
            Assert.Equal((byte)'{', File.ReadAllBytes(path)[0]);
            Assert.Equal(Small().Map.Entries, loaded.Map.Entries);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Load_RejectsAFileThatHoldsAnotherKlid()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("LayoutMapSnapshotTests");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "00000409.json"), SmallJson);

            Assert.Throws<InvalidDataException>(() => LayoutMapSnapshot.Load(directory.FullName, "00000409"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Load_RejectsAMalformedKlid() =>
        Assert.Throws<ArgumentException>(() => LayoutMapSnapshot.Load(Path.GetTempPath(), "../00000409"));

    private static LayoutMapSnapshot Small() => new(
        "00000419",
        "ru",
        "Russian",
        "10.0.26300.9974",
        new LayoutMap(
        [
            new LayoutMapEntry(_q, ModifierState.Shift | ModifierState.CapsLock, "й", IsDeadKey: false),
            new LayoutMapEntry(_equals, ModifierState.AltGr, "´", IsDeadKey: true),
            new LayoutMapEntry(_q, ModifierState.None, "й", IsDeadKey: false),
        ]));

    /// <summary>The documented document with one change; the original text must occur in it.</summary>
    private static string Mutated(string original, string replacement)
    {
        string json = SmallJson.ReplaceLineEndings("\n");
        Assert.Contains(original, json, StringComparison.Ordinal);
        return json.Replace(original, replacement, StringComparison.Ordinal);
    }
}
