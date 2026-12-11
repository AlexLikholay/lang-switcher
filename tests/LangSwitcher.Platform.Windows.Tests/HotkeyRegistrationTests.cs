using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The conflict check of ADR-0040 (ticket 074): a chord another program registered with <c>RegisterHotKey</c> is taken; the
/// check registers nothing it keeps. The other program is a thread of the test process with a registration of its own, as
/// Windows tells registrations apart by thread.
/// </summary>
public sealed class HotkeyRegistrationTests
{
    private const uint ModAlt = 0x1;
    private const uint ModControl = 0x2;
    private const uint ModShift = 0x4;

    private static readonly ScanCode _f24 = new(0x76, IsExtended: false);
    private static readonly ModifierState _ctrlAltShift = ModifierState.Ctrl | ModifierState.Alt | ModifierState.Shift;

    [Theory]
    [InlineData(0x76, 0x87)] // F24
    [InlineData(0x45, 0x13)] // Pause, which shares its make code with Num Lock
    public void AChordAnotherThreadRegistered_IsTaken_AndFreeOnceItIsUnregistered(byte makeCode, uint virtualKey)
    {
        var chord = new KeyChord(_ctrlAltShift, new ScanCode(makeCode, IsExtended: false));
        HotkeyAvailability before = HotkeyRegistration.Check(chord);

        HotkeyAvailability whileRegistered;
        using (OtherThreadsHotkey.Register(ModControl | ModAlt | ModShift, virtualKey))
        {
            whileRegistered = HotkeyRegistration.Check(chord);
        }

        HotkeyAvailability after = HotkeyRegistration.Check(chord);

        Assert.Equal(HotkeyAvailability.Free, before);
        Assert.Equal(HotkeyAvailability.Taken, whileRegistered);
        Assert.Equal(HotkeyAvailability.Free, after);
    }

    [Fact]
    public void TheCheck_KeepsNoRegistration()
    {
        var chord = new KeyChord(_ctrlAltShift, _f24);

        _ = HotkeyRegistration.Check(chord);

        using OtherThreadsHotkey other = OtherThreadsHotkey.Register(ModControl | ModAlt | ModShift, 0x87);
        Assert.True(other.Registered);
    }

    [Fact]
    public void TheCheck_OfAChordOfNoKey_IsUnavailable() =>
        Assert.Equal(HotkeyAvailability.Unavailable, HotkeyRegistration.Check(default));

    /// <summary>A hotkey registered by a thread of its own until disposed, as another application would.</summary>
    private sealed class OtherThreadsHotkey : IDisposable
    {
        private readonly ManualResetEventSlim _release = new();
        private readonly Thread _thread;

        private OtherThreadsHotkey(uint modifiers, uint virtualKey)
        {
            using var registered = new ManualResetEventSlim();
            _thread = new Thread(() =>
            {
                Registered = NativeMethods.RegisterHotKey(0, 0x7E57, modifiers, virtualKey);
                registered.Set();
                _release.Wait();
                if (Registered)
                {
                    _ = NativeMethods.UnregisterHotKey(0, 0x7E57);
                }
            })
            { IsBackground = true };
            _thread.Start();
            registered.Wait();
        }

        internal bool Registered { get; private set; }

        internal static OtherThreadsHotkey Register(uint modifiers, uint virtualKey)
        {
            var hotkey = new OtherThreadsHotkey(modifiers, virtualKey);
            Assert.True(hotkey.Registered, "The other thread could not register the hotkey: another program has it.");
            return hotkey;
        }

        public void Dispose()
        {
            _release.Set();
            _thread.Join();
            _release.Dispose();
        }
    }
}
