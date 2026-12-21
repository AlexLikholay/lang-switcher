using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The engine's state machine (ARCHITECTURE §4.2, ticket 031; decisions of 2026-12-04): every state × every event, the
/// order in which states win where several apply, and which states arm the gate, buffer and allow manual conversion.
/// </summary>
public sealed class EngineStateMachineTests
{
    /// <summary>What can happen to the engine: the user's pause and resume, and a focus snapshot of each kind.</summary>
    public enum Event
    {
        Pause,
        Resume,
        Field,
        PasswordField,
        ExcludedApp,
        ElevatedWindow,
        UnknownField,
        NotClassified,
    }

    private static readonly AppProfile _disabled = AppProfile.Default with { IsDisabled = true };

    /// <summary>The whole table: each state the engine can be in, each event, and the state after it.</summary>
    public static TheoryData<EngineState, Event, EngineState> Table => new()
    {
        { EngineState.Active, Event.Pause, EngineState.Paused },
        { EngineState.Active, Event.Resume, EngineState.Active },
        { EngineState.Active, Event.Field, EngineState.Active },
        { EngineState.Active, Event.PasswordField, EngineState.PasswordField },
        { EngineState.Active, Event.ExcludedApp, EngineState.Excluded },
        { EngineState.Active, Event.ElevatedWindow, EngineState.Unsupported },
        { EngineState.Active, Event.UnknownField, EngineState.Active },
        { EngineState.Active, Event.NotClassified, EngineState.Active },

        { EngineState.Paused, Event.Pause, EngineState.Paused },
        { EngineState.Paused, Event.Resume, EngineState.Active },
        { EngineState.Paused, Event.Field, EngineState.Paused },
        { EngineState.Paused, Event.PasswordField, EngineState.Paused },
        { EngineState.Paused, Event.ExcludedApp, EngineState.Paused },
        { EngineState.Paused, Event.ElevatedWindow, EngineState.Paused },
        { EngineState.Paused, Event.UnknownField, EngineState.Paused },
        { EngineState.Paused, Event.NotClassified, EngineState.Paused },

        { EngineState.Excluded, Event.Pause, EngineState.Paused },
        { EngineState.Excluded, Event.Resume, EngineState.Excluded },
        { EngineState.Excluded, Event.Field, EngineState.Active },
        { EngineState.Excluded, Event.PasswordField, EngineState.PasswordField },
        { EngineState.Excluded, Event.ExcludedApp, EngineState.Excluded },
        { EngineState.Excluded, Event.ElevatedWindow, EngineState.Unsupported },
        { EngineState.Excluded, Event.UnknownField, EngineState.Active },
        { EngineState.Excluded, Event.NotClassified, EngineState.Active },

        { EngineState.PasswordField, Event.Pause, EngineState.Paused },
        { EngineState.PasswordField, Event.Resume, EngineState.PasswordField },
        { EngineState.PasswordField, Event.Field, EngineState.Active },
        { EngineState.PasswordField, Event.PasswordField, EngineState.PasswordField },
        { EngineState.PasswordField, Event.ExcludedApp, EngineState.Excluded },
        { EngineState.PasswordField, Event.ElevatedWindow, EngineState.Unsupported },
        { EngineState.PasswordField, Event.UnknownField, EngineState.Active },
        { EngineState.PasswordField, Event.NotClassified, EngineState.Active },

        { EngineState.Unsupported, Event.Pause, EngineState.Paused },
        { EngineState.Unsupported, Event.Resume, EngineState.Unsupported },
        { EngineState.Unsupported, Event.Field, EngineState.Active },
        { EngineState.Unsupported, Event.PasswordField, EngineState.PasswordField },
        { EngineState.Unsupported, Event.ExcludedApp, EngineState.Excluded },
        { EngineState.Unsupported, Event.ElevatedWindow, EngineState.Unsupported },
        { EngineState.Unsupported, Event.UnknownField, EngineState.Active },
        { EngineState.Unsupported, Event.NotClassified, EngineState.Active },

        { EngineState.Degraded, Event.Pause, EngineState.Paused },
        { EngineState.Degraded, Event.Resume, EngineState.Degraded },
        { EngineState.Degraded, Event.Field, EngineState.Degraded },
        { EngineState.Degraded, Event.PasswordField, EngineState.PasswordField },
        { EngineState.Degraded, Event.ExcludedApp, EngineState.Excluded },
        { EngineState.Degraded, Event.ElevatedWindow, EngineState.Unsupported },
        { EngineState.Degraded, Event.UnknownField, EngineState.Degraded },
        { EngineState.Degraded, Event.NotClassified, EngineState.Degraded },
    };

    [Theory]
    [MemberData(nameof(Table))]
    public void EachState_OnEachEvent_GoesToTheStateOfTheTable(EngineState from, Event happening, EngineState expected)
    {
        EngineStateMachine machine = In(from);

        bool changed = Apply(machine, happening);

        Assert.Equal(expected, machine.State);
        Assert.Equal(expected != from, changed);
    }

    [Fact]
    public void TheTable_CoversEveryStateAndEveryEvent()
    {
        var covered = Table.Select(row => (row.Data.Item1, row.Data.Item2)).ToHashSet();

        Assert.Equal(Enum.GetValues<EngineState>().Length * Enum.GetValues<Event>().Length, covered.Count);
    }

    [Theory]
    [InlineData(false, EngineState.Active)]
    [InlineData(true, EngineState.Degraded)]
    public void ANewMachine_IsActive_OrDegradedWhenALanguageHasNoPack(bool degraded, EngineState expected)
    {
        Assert.Equal(expected, new EngineStateMachine(degraded).State);
    }

    [Theory]
    [InlineData(Event.PasswordField, EngineState.PasswordField)]
    [InlineData(Event.ExcludedApp, EngineState.Excluded)]
    [InlineData(Event.ElevatedWindow, EngineState.Unsupported)]
    [InlineData(Event.Field, EngineState.Active)]
    public void AResume_ReturnsToTheStateOfTheFocusFollowedWhilePaused(Event whilePaused, EngineState expected)
    {
        EngineStateMachine machine = In(EngineState.Paused);
        Apply(machine, whilePaused);

        machine.Resume();

        Assert.Equal(expected, machine.State);
    }

    [Theory]
    [InlineData(Event.Field, EngineState.Degraded, true)]
    [InlineData(Event.UnknownField, EngineState.Degraded, true)]
    [InlineData(Event.PasswordField, EngineState.PasswordField, false)]
    [InlineData(Event.ExcludedApp, EngineState.Excluded, false)]
    [InlineData(Event.Pause, EngineState.Paused, false)]
    public void Degrading_TurnsActiveIntoDegraded_AndLeavesTheOtherStates(Event before, EngineState expected, bool changes)
    {
        var machine = new EngineStateMachine(degraded: false);
        Apply(machine, before);

        bool changed = machine.Degrade();

        Assert.Equal(expected, machine.State);
        Assert.Equal(changes, changed);
        Apply(machine, Event.Resume);
        Apply(machine, Event.Field);
        Assert.Equal(EngineState.Degraded, machine.State);
    }

    [Theory]
    [InlineData(Event.Field, EngineState.Active, true)]
    [InlineData(Event.UnknownField, EngineState.Active, true)]
    [InlineData(Event.PasswordField, EngineState.PasswordField, false)]
    [InlineData(Event.ExcludedApp, EngineState.Excluded, false)]
    [InlineData(Event.Pause, EngineState.Paused, false)]
    public void Restoring_TurnsDegradedIntoActive_AndLeavesTheOtherStates(Event before, EngineState expected, bool changes)
    {
        // Ticket 093: the language without a pack was disabled in the settings.
        var machine = new EngineStateMachine(degraded: true);
        Apply(machine, before);

        bool changed = machine.Restore();

        Assert.Equal(expected, machine.State);
        Assert.Equal(changes, changed);
        Apply(machine, Event.Resume);
        Apply(machine, Event.Field);
        Assert.Equal(EngineState.Active, machine.State);
    }

    [Fact]
    public void ADegradedMachine_ResumesToDegraded()
    {
        var machine = new EngineStateMachine(degraded: true);
        machine.Pause();

        machine.Resume();

        Assert.Equal(EngineState.Degraded, machine.State);
    }

    [Theory]
    [InlineData(true, true, PasswordStatus.Password, EngineState.Unsupported)]
    [InlineData(true, false, PasswordStatus.Password, EngineState.Unsupported)]
    [InlineData(true, true, PasswordStatus.NotPassword, EngineState.Unsupported)]
    [InlineData(false, true, PasswordStatus.Password, EngineState.Excluded)]
    public void WhereSeveralStatesApply_UnsupportedWinsOverExcluded_WhichWinsOverPasswordField(
        bool elevated, bool disabled, PasswordStatus status, EngineState expected)
    {
        var machine = new EngineStateMachine(degraded: true);

        machine.Follow(
            FocusSnapshots.Field("both", status) with { IsElevated = elevated }, disabled ? _disabled : AppProfile.Default);

        Assert.Equal(expected, machine.State);
    }

    [Theory]
    [InlineData(EngineState.Active, true)]
    [InlineData(EngineState.Degraded, true)]
    [InlineData(EngineState.Paused, false)]
    [InlineData(EngineState.Excluded, false)]
    [InlineData(EngineState.PasswordField, false)]
    [InlineData(EngineState.Unsupported, false)]
    public void OnlyActiveAndDegraded_CorrectAutomatically(EngineState state, bool expected)
    {
        Assert.Equal(expected, In(state).CorrectsAutomatically);
    }

    [Theory]
    [InlineData(Event.Field, true)]
    [InlineData(Event.UnknownField, true)]
    [InlineData(Event.PasswordField, false)]
    [InlineData(Event.ExcludedApp, false)]
    [InlineData(Event.ElevatedWindow, false)]
    public void WhilePaused_TheFocusStillDecides_WhetherKeysAreBufferedAndConvertedManually(Event focus, bool expected)
    {
        // Paused stops automatic correction only (decision of 2026-12-04): manual conversion still works where the focus allows it.
        EngineStateMachine machine = In(EngineState.Paused);
        Apply(machine, focus);

        Assert.Equal(expected, machine.FocusAllowsManualConversion);
    }

    [Theory]
    [InlineData(Event.Field, true)]
    [InlineData(Event.UnknownField, true)]
    [InlineData(Event.NotClassified, false)]
    [InlineData(Event.PasswordField, false)]
    [InlineData(Event.ExcludedApp, false)]
    [InlineData(Event.ElevatedWindow, false)]
    public void ManualConversion_NeedsAClassifiedFocus_ThatIsNoPasswordField_InNoExcludedApp_OrElevatedWindow(Event focus, bool expected)
    {
        var machine = new EngineStateMachine(degraded: false);

        Apply(machine, focus);

        Assert.Equal(expected, machine.FocusAllowsManualConversion);
    }

    [Theory]
    [InlineData(Event.ExcludedApp, false)]
    [InlineData(Event.ElevatedWindow, false)]
    [InlineData(Event.Field, true)]
    [InlineData(Event.PasswordField, true)]
    [InlineData(Event.NotClassified, true)]
    public void AnExcludedApp_AndAnElevatedWindow_AreNotBuffered(Event focus, bool expected)
    {
        // A password field and a focus that is not classified keep nothing anyway (the token buffer's own rule).
        var machine = new EngineStateMachine(degraded: false);

        Apply(machine, focus);

        Assert.Equal(expected, machine.FocusMayBuffer);
    }

    /// <summary>A machine in a state, reached by the events that lead there.</summary>
    private static EngineStateMachine In(EngineState state)
    {
        var machine = new EngineStateMachine(degraded: state == EngineState.Degraded);
        Apply(machine, Event.Field);
        switch (state)
        {
            case EngineState.Paused:
                Apply(machine, Event.Pause);
                break;
            case EngineState.Excluded:
                Apply(machine, Event.ExcludedApp);
                break;
            case EngineState.PasswordField:
                Apply(machine, Event.PasswordField);
                break;
            case EngineState.Unsupported:
                Apply(machine, Event.ElevatedWindow);
                break;
            default:
                break;
        }

        Assert.Equal(state, machine.State);
        return machine;
    }

    private static bool Apply(EngineStateMachine machine, Event happening) => happening switch
    {
        Event.Pause => machine.Pause(),
        Event.Resume => machine.Resume(),
        Event.Field => machine.Follow(FocusSnapshots.TextField, AppProfile.Default),
        Event.PasswordField => machine.Follow(FocusSnapshots.PasswordField, AppProfile.Default),
        Event.ExcludedApp => machine.Follow(FocusSnapshots.FieldOf("keepassxc.exe"), _disabled),
        Event.ElevatedWindow => machine.Follow(FocusSnapshots.TextField with { IsElevated = true }, AppProfile.Default),
        Event.UnknownField => machine.Follow(FocusSnapshots.UnknownField, AppProfile.Default),
        Event.NotClassified => machine.Follow(default, AppProfile.Default),
        _ => throw new ArgumentOutOfRangeException(nameof(happening)),
    };
}
