using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>What the builder makes of each translation, on a scripted translator (no Windows layout involved).</summary>
public sealed class LayoutMapBuilderTests
{
    private static readonly ScanCode _q = new(0x10, IsExtended: false);
    private static readonly ScanCode _equals = new(0x0D, IsExtended: false);
    private static readonly ScanCode _bracket = new(0x1A, IsExtended: false);
    private static readonly ScanCode _space = new(0x39, IsExtended: false);

    [Fact]
    public void Build_TranslatesEveryKeyOfTheAlphanumericBlockInEveryRenderingState()
    {
        var translator = new ScriptedTranslator();

        LayoutMapBuilder.Build(translator);

        ScanCode[] block =
        [
            .. Codes(0x29, 0x29), .. Codes(0x02, 0x0D),
            .. Codes(0x10, 0x1B), .. Codes(0x2B, 0x2B),
            .. Codes(0x1E, 0x28),
            .. Codes(0x56, 0x56), .. Codes(0x2C, 0x35),
        ];
        ModifierState[] states =
        [
            ModifierState.None, ModifierState.Shift, ModifierState.AltGr, ModifierState.Shift | ModifierState.AltGr,
            ModifierState.CapsLock, ModifierState.Shift | ModifierState.CapsLock,
            ModifierState.AltGr | ModifierState.CapsLock, ModifierState.Shift | ModifierState.AltGr | ModifierState.CapsLock,
        ];
        Assert.Equal(48, block.Length);
        Assert.Equal(
            Ordered(block.SelectMany(key => states.Select(modifiers => (key, modifiers)))),
            Ordered(translator.Requests.Where(request => request.Key != _space)));
    }

    [Fact]
    public void Build_RecordsTextsAndDeadKeysAndLeavesOutKeysThatTypeNothing()
    {
        var translator = new ScriptedTranslator
        {
            [(_q, ModifierState.None)] = new KeyTranslation("й", IsDeadKey: false),
            [(_q, ModifierState.Shift)] = new KeyTranslation("Й", IsDeadKey: false),
            [(_equals, ModifierState.AltGr)] = new KeyTranslation("´", IsDeadKey: true),
        };

        LayoutMap? map = LayoutMapBuilder.Build(translator);

        Assert.NotNull(map);
        Assert.Equal(
            [
                new LayoutMapEntry(_equals, ModifierState.AltGr, "´", IsDeadKey: true),
                new LayoutMapEntry(_q, ModifierState.None, "й", IsDeadKey: false),
                new LayoutMapEntry(_q, ModifierState.Shift, "Й", IsDeadKey: false),
            ],
            map.Entries);
    }

    [Theory]
    [InlineData("\u001B")]
    [InlineData("\u0000")]
    [InlineData("a\u007F")]
    public void Build_LeavesOutControlCharacters(string text)
    {
        var translator = new ScriptedTranslator { [(_bracket, ModifierState.AltGr)] = new KeyTranslation(text, IsDeadKey: false) };

        LayoutMap? map = LayoutMapBuilder.Build(translator);

        Assert.NotNull(map);
        Assert.Empty(map.Entries);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("\U0001D49C")]
    public void Build_KeepsTextsOfSeveralCharacters(string text)
    {
        var translator = new ScriptedTranslator { [(_bracket, ModifierState.None)] = new KeyTranslation(text, IsDeadKey: false) };

        LayoutMap? map = LayoutMapBuilder.Build(translator);

        Assert.NotNull(map);
        Assert.Equal(text, Assert.Single(map.Entries).Text);
    }

    [Theory]
    [InlineData("´", true)]
    [InlineData("´", false)]
    [InlineData("", false)]
    public void Build_MakesNoMapWhileADeadKeyIsPending(string spaceText, bool spaceIsDeadKey)
    {
        var translator = new ScriptedTranslator { SpaceTranslations = [new KeyTranslation(spaceText, spaceIsDeadKey)] };

        Assert.Null(LayoutMapBuilder.Build(translator));
        Assert.Equal([(_space, ModifierState.None)], translator.Requests);
    }

    [Fact]
    public void Build_MakesNoMapWhenADeadKeyBecomesPendingWhileItBuilds()
    {
        var translator = new ScriptedTranslator
        {
            [(_q, ModifierState.None)] = new KeyTranslation("й", IsDeadKey: false),
            SpaceTranslations = [new KeyTranslation(" ", IsDeadKey: false), new KeyTranslation("´", IsDeadKey: false)],
        };

        Assert.Null(LayoutMapBuilder.Build(translator));
        Assert.Equal((_space, ModifierState.None), translator.Requests[^1]);
    }

    private static IEnumerable<ScanCode> Codes(byte first, byte last) =>
        Enumerable.Range(first, last - first + 1).Select(code => new ScanCode((byte)code, IsExtended: false));

    private static (ScanCode Key, ModifierState Modifiers)[] Ordered(IEnumerable<(ScanCode Key, ModifierState Modifiers)> requests) =>
        [.. requests.OrderBy(request => request.Key.Value).ThenBy(request => request.Modifiers)];

    /// <summary>
    /// Types what it was given and nothing else; Space types a space unless <see cref="SpaceTranslations"/> says
    /// otherwise (one translation per request, the last one repeated).
    /// </summary>
    private sealed class ScriptedTranslator : IKeyTranslator
    {
        private readonly Dictionary<(ScanCode, ModifierState), KeyTranslation> _translations = [];

        public IReadOnlyList<KeyTranslation> SpaceTranslations { get; init; } = [new KeyTranslation(" ", IsDeadKey: false)];

        public List<(ScanCode Key, ModifierState Modifiers)> Requests { get; } = [];

        public KeyTranslation this[(ScanCode Key, ModifierState Modifiers) request]
        {
            get => _translations[request];
            set => _translations[request] = value;
        }

        public KeyTranslation Translate(ScanCode key, ModifierState modifiers)
        {
            Requests.Add((key, modifiers));
            if (key == _space && modifiers == ModifierState.None)
            {
                int spaces = Requests.Count(request => request.Key == _space) - 1;
                return SpaceTranslations[Math.Min(spaces, SpaceTranslations.Count - 1)];
            }

            return _translations.GetValueOrDefault((key, modifiers));
        }
    }
}
