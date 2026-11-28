using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

public sealed class ScanCodeTests
{
    [Fact]
    public void RightCtrl_SharesTheMakeCodeOfLeftCtrl_AndDiffersByTheExtendedFlag()
    {
        var leftCtrl = new ScanCode(0x1D, IsExtended: false);
        var rightCtrl = new ScanCode(0x1D, IsExtended: true);

        Assert.Equal(leftCtrl.MakeCode, rightCtrl.MakeCode);
        Assert.NotEqual(leftCtrl, rightCtrl);
        Assert.Equal((ushort)0x001D, leftCtrl.Value);
        Assert.Equal((ushort)0xE01D, rightCtrl.Value);
    }

    [Fact]
    public void Value_RoundTripsEveryMakeCodeWithAndWithoutTheExtendedFlag()
    {
        for (int makeCode = 0; makeCode <= byte.MaxValue; makeCode++)
        {
            foreach (bool isExtended in new[] { false, true })
            {
                var scanCode = new ScanCode((byte)makeCode, isExtended);

                ScanCode roundTripped = ScanCode.FromValue(scanCode.Value);

                Assert.Equal(scanCode, roundTripped);
                Assert.Equal(isExtended, roundTripped.IsExtended);
                Assert.Equal(makeCode, roundTripped.MakeCode);
            }
        }
    }

    [Theory]
    [InlineData(0xE11D)] // E1 prefix (Pause/Break in the scan-code byte stream): not a single key's code
    [InlineData(0x011D)]
    [InlineData(0xFF00)]
    public void FromValue_RejectsAHighByteOtherThanTheExtendedPrefix(int value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ScanCode.FromValue((ushort)value));

    [Fact]
    public void ToString_ShowsTheValueInHex()
    {
        Assert.Equal("0x001D", new ScanCode(0x1D, IsExtended: false).ToString());
        Assert.Equal("0xE01D", new ScanCode(0x1D, IsExtended: true).ToString());
    }
}
