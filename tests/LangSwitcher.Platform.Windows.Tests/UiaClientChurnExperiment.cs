using System.Diagnostics;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Ticket 009, temporary experiment (removed before the pull request): after a provider's UIA call to a hung Edit control
/// (as <c>WindowsTextVerifierTests.AWindowThatHangs_…</c> leaves it), is a RichEdit read without its text pattern, or
/// slowly, more often when the provider is disposed at once than when the call is waited for first? Reports counts;
/// asserts nothing.
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class UiaClientChurnExperiment(ITestOutputHelper output)
{
    [Fact]
    public async Task Experiment()
    {
        string[] variants = ["at once", "wait"];
        var results = variants.ToDictionary(v => v, _ => new List<string>());
        var bad = variants.ToDictionary(v => v, _ => 0);
        var slow = variants.ToDictionary(v => v, _ => 0);
        for (int i = 0; i < 20 * variants.Length; i++)
        {
            string variant = variants[i % variants.Length];
            using (TestWindow hanging = TestWindow.Open(TestEdit.SingleLine))
            {
                hanging.SetEditText("x token");
                using var provider = new WindowsFocusContextProvider(
                    new RecordingDiagnosticsSink(), new Win32FocusReader(), static () => new UiaFocusReader(), FocusTimings.Default, hookWinEvents: true);
                _ = SpinWait.SpinUntil(() => provider.Current.CanReadText, TimeSpan.FromSeconds(5));
                var verifier = new WindowsTextVerifier(provider);
                hanging.Hang(TimeSpan.FromSeconds(2));
                _ = await verifier.TextBeforeCaretEndsWithAsync("token", TimeSpan.FromMilliseconds(30));
                _ = await verifier.TextBeforeCaretEndsWithAsync("token", TimeSpan.FromMilliseconds(30));
                if (variant == "wait")
                {
                    _ = SpinWait.SpinUntil(() => !provider.IsUiaThreadAtWork, TimeSpan.FromSeconds(4));
                }
            }

            using TestWindow rich = TestWindow.Open(TestEdit.RichEdit);
            rich.SetEditText("x");
            string line = string.Empty;
            bool isBad = false;
            bool isSlow = false;
            var thread = new Thread(() =>
            {
                using var reader = new UiaFocusReader();
                var until = Stopwatch.StartNew();
                List<string> reads = [];
                while (until.Elapsed < TimeSpan.FromSeconds(3))
                {
                    long start = Stopwatch.GetTimestamp();
                    FocusRead read = reader.Read();
                    double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    reads.Add($"{read.Status} {ms:F0} ms pattern {read.Element?.HasTextPattern}");
                    isSlow |= ms > 50;
                    if (read.Element is { HasKeyboardFocus: true } element)
                    {
                        isBad = !element.HasTextPattern;
                        break;
                    }

                    Thread.Sleep(25);
                }

                line = string.Join(", ", reads);
            });
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            thread.Join();
            results[variant].Add(line);
            bad[variant] += isBad ? 1 : 0;
            slow[variant] += isSlow ? 1 : 0;
        }

        foreach (string variant in variants)
        {
            output.WriteLine($"{variant}: without text pattern {bad[variant]} of 20, a read over 50 ms in {slow[variant]}; reads: [{string.Join(" | ", results[variant])}]");
        }
    }
}
