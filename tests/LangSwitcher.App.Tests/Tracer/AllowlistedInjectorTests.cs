using LangSwitcher.App.Tracer;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Tests.Tracer;

/// <summary>
/// The tracer host's last check before a correction (ticket 015, tracer-only): the foreground process is read again
/// when the plan is applied, and a process off the allowlist gets nothing.
/// </summary>
public sealed class AllowlistedInjectorTests
{
    private static readonly ReplacementPlan _privet = new(6, "привет", BoundaryKind.Space, new LayoutId("00000419"), "ghbdtn");
    private static readonly GateEpoch _epoch = new(1);

    [Fact]
    public async Task InAnAllowlistedProcess_ThePlanGoesToTheInjector()
    {
        var injector = new RecordingInjector();
        var allowlisted = new AllowlistedInjector(injector, TracerAllowlist.Notepad, () => "Notepad.exe");

        InjectionResult result = await allowlisted.ApplyAsync(_privet, _epoch);

        Assert.Equal([(_privet, (GateEpoch?)_epoch)], injector.Calls);
        Assert.Equal(RecordingInjector.Applied, result);
    }

    [Theory]
    [InlineData("wordpad.exe")]
    [InlineData(null)]
    public async Task InAnyOtherProcess_NothingIsSent(string? foreground)
    {
        var injector = new RecordingInjector();
        var allowlisted = new AllowlistedInjector(injector, TracerAllowlist.Notepad, () => foreground);

        InjectionResult result = await allowlisted.ApplyAsync(_privet, _epoch);

        // A press and a release for each of the 6 Backspaces, the 6 letters and the Space (ticket 013); none sent.
        Assert.Empty(injector.Calls);
        Assert.Equal(new InjectionResult(InjectionStatus.NotInserted, 26, 0), result);
    }

    [Fact]
    public async Task TheForeground_IsReadAgainForEveryPlan()
    {
        var injector = new RecordingInjector();
        string foreground = "notepad.exe";
        var allowlisted = new AllowlistedInjector(injector, TracerAllowlist.Notepad, () => foreground);

        InjectionResult first = await allowlisted.ApplyAsync(_privet, _epoch);
        foreground = "chrome.exe";
        InjectionResult second = await allowlisted.ApplyAsync(_privet, new GateEpoch(2));

        Assert.Equal((InjectionStatus.Applied, InjectionStatus.NotInserted), (first.Status, second.Status));
        Assert.Single(injector.Calls);
    }

    /// <summary>An injector that records its calls and applies every plan.</summary>
    private sealed class RecordingInjector : ITextInjector
    {
        internal static readonly InjectionResult Applied = new(InjectionStatus.Applied, 26, 26);

        internal List<(ReplacementPlan Plan, GateEpoch? HeldGate)> Calls { get; } = [];

        public Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
        {
            Calls.Add((plan, heldGate));
            return Task.FromResult(Applied);
        }
    }
}
