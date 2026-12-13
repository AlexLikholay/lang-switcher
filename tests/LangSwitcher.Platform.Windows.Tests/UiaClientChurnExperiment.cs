using System.Diagnostics;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Ticket 009, temporary experiment (removed before the pull request): does a UIA client created right after the
/// process's other clients were released read a RichEdit control without its text pattern more often than one created
/// while another client stays alive? Reports counts; asserts nothing.
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class UiaClientChurnExperiment(ITestOutputHelper output)
{
    [Fact]
    public void Experiment()
    {
        string[] conditions = ["churn", "held", "pause"];
        var results = conditions.ToDictionary(c => c, _ => new List<(bool Pattern, double Ms, bool WarmOk)>());
        UiaFocusReader? held = null;
        for (int i = 0; i < 40 * conditions.Length; i++)
        {
            string condition = conditions[i % conditions.Length];
            using TestWindow window = TestWindow.Open(TestEdit.RichEdit);
            window.SetEditText("x");
            (bool, double, bool) result = default;
            var thread = new Thread(() =>
            {
                if (condition == "held")
                {
                    held ??= new UiaFocusReader();
                }
                else
                {
                    held?.Dispose();
                    held = null;
                }

                bool warmOk = false;
                using (var first = new UiaFocusReader())
                {
                    var until = Stopwatch.StartNew();
                    while (until.Elapsed < TimeSpan.FromSeconds(5))
                    {
                        if (first.Read() is { Status: FocusReadStatus.Read, Element: { HasTextPattern: true, HasKeyboardFocus: true } })
                        {
                            warmOk = true;
                            break;
                        }

                        Thread.Sleep(25);
                    }
                }

                if (condition == "pause")
                {
                    Thread.Sleep(200);
                }

                using var second = new UiaFocusReader();
                long start = Stopwatch.GetTimestamp();
                FocusRead read = second.Read();
                result = (read.Element is { HasTextPattern: true }, Stopwatch.GetElapsedTime(start).TotalMilliseconds, warmOk);
            });
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            thread.Join();
            results[condition].Add(result);
        }

        new Thread(() => held?.Dispose()).Start();
        foreach ((string condition, List<(bool Pattern, double Ms, bool WarmOk)> list) in results)
        {
            output.WriteLine(
                $"{condition}: without text pattern {list.Count(r => !r.Pattern)} of {list.Count}; warm-up failed {list.Count(r => !r.WarmOk)}; "
                + $"read ms max {list.Max(r => r.Ms):F1}, over 50 ms {list.Count(r => r.Ms > 50)}; without pattern at [{string.Join(", ", list.Where(r => !r.Pattern).Select(r => $"{r.Ms:F0} ms"))}]");
        }
    }
}
