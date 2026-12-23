using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Tests.Shared;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The token buffer (CONTEXT, tickets 014 and 021): printable keys append, Backspace takes the last key back, a word
/// boundary ends the token, which the buffer keeps as its previous token with the boundary's kind; every buffer reset
/// trigger empties both, while modifier keys pressed alone change nothing (ADR-0021). Nothing is buffered until the
/// focus is classified, nor in a password field (ADR-0010); a token the buffer did not see whole is incomplete. It gives
/// every row's count of the spec table it shares with the hook's counter (ticket 012), so the hook holds a boundary only
/// when the engine's token has 3 or more printable keys.
/// </summary>
public sealed class TokenBufferTests
{
    /// <summary>The buffer reset triggers of CONTEXT, each as what the engine gets for it.</summary>
    private static readonly Dictionary<string, Action<TokenBuffer>> _resetTriggers = new()
    {
        ["mouse button down"] = buffer => buffer.Apply(new MouseDown()),
        ["focus change"] = buffer => buffer.Apply(FocusSnapshots.OtherTextField),
        ["navigation key"] = buffer => Apply(buffer, Typing.Tap(KeyKind.Navigation)),
        ["Delete"] = buffer => Apply(buffer, Typing.Tap(KeyKind.Delete)),
        ["Escape"] = buffer => Apply(buffer, Typing.Tap(KeyKind.Escape)),
        ["function key"] = buffer => Apply(buffer, Typing.Tap(KeyKind.Function)),
        ["a key no layout map covers (Insert, the numpad with Num Lock on, ...)"] = buffer => Apply(buffer, Typing.Tap(KeyKind.Other)),
        ["Ctrl shortcut"] = buffer => Apply(buffer, Typing.Chord(Layouts.Us, 'c', ModifierState.Ctrl)),
        ["Alt shortcut"] = buffer => Apply(buffer, Typing.Chord(Layouts.Us, 'f', ModifierState.Alt)),
        ["Win shortcut"] = buffer => Apply(buffer, Typing.Chord(Layouts.Us, 'd', ModifierState.Win)),
        ["the user's layout switch"] = buffer => buffer.Apply(new LayoutChanged(Layouts.Russian.Id, IsUserInitiated: true)),
        ["foreign input"] = buffer => buffer.Apply(new ForeignInput()),
    };

    public static TheoryData<string> Rows => PrintableKeyCountSpec.Names;

    public static TheoryData<string> ResetTriggers => [.. _resetTriggers.Keys];

    /// <summary>
    /// The reset triggers that leave no doubt about the token after them: all but a focus change and the user's layout
    /// switch, which the platform may report after keys typed after it (decision of 2026-12-11, ticket 073).
    /// </summary>
    public static TheoryData<string> ResetTriggersThatLeaveNoDoubt =>
        [.. _resetTriggers.Keys.Where(trigger => trigger is not ("focus change" or "the user's layout switch"))];

    public static TheoryData<KeyKind> ModifierKeys =>
    [
        KeyKind.LeftShift, KeyKind.RightShift, KeyKind.LeftCtrl, KeyKind.RightCtrl, KeyKind.LeftAlt, KeyKind.RightAlt,
        KeyKind.LeftWin, KeyKind.RightWin, KeyKind.CapsLock,
    ];

    public static TheoryData<KeyKind, BoundaryKind> Boundaries => new()
    {
        { KeyKind.Space, BoundaryKind.Space },
        { KeyKind.Enter, BoundaryKind.Enter },
        { KeyKind.Tab, BoundaryKind.Tab },
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public void Count_FollowsTheSpecTable(string row)
    {
        PrintableKeyCountRow spec = PrintableKeyCountSpec.Row(row);
        TokenBuffer buffer = Focused();

        foreach (InputEvent inputEvent in spec.Events)
        {
            buffer.Apply(inputEvent);
        }

        Assert.Equal(spec.Count, buffer.Current.Keys.Length);
    }

    [Fact]
    public void TheBuffer_HoldsNothingAtFirst()
    {
        var buffer = new TokenBuffer();

        Assert.True(buffer.Current.Keys.IsEmpty);
        Assert.False(buffer.Current.IsIncomplete);
        Assert.True(buffer.Current.IsUnproved);
        AssertNoPreviousToken(buffer);
    }

    [Fact]
    public void PrintableKeyDowns_AreKeptInOrder_WithTheirModifiers()
    {
        TokenBuffer buffer = Focused();

        Apply(buffer, Typing.Stream(Layouts.Us, "Ghbdtn"));

        AssertKeys("Ghbdtn", buffer.Current.Keys);
        Assert.Equal(ModifierState.Shift, buffer.Current.Keys[0].Modifiers);
        Assert.Equal(BoundaryKind.None, buffer.Current.Boundary);
    }

    [Fact]
    public void Backspace_TakesTheLastKeyBack()
    {
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ghx"), .. Typing.Tap(KeyKind.Backspace), .. Typing.Stream(Layouts.Us, "b")]);

        AssertKeys("ghb", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
    }

    [Theory]
    [MemberData(nameof(ResetTriggers))]
    public void AResetTrigger_EmptiesTheToken_AndDropsThePreviousOne(string trigger)
    {
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "cd")]);

        _resetTriggers[trigger](buffer);

        Assert.True(buffer.Current.Keys.IsEmpty);
        AssertNoPreviousToken(buffer);

        // The keys after it start the next token.
        Apply(buffer, Typing.Stream(Layouts.Us, "ef"));
        AssertKeys("ef", buffer.Current.Keys);
        Assert.True(buffer.Current.IsUnproved);

        // The boundary after it proves the one after.
        Apply(buffer, [.. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "gh")]);
        Assert.True(buffer.Previous.IsUnproved);
        Assert.False(buffer.Current.IsUnproved);
    }

    [Theory]
    [MemberData(nameof(ResetTriggersThatLeaveNoDoubt))]
    public void AResetTrigger_StartsACompleteToken(string trigger)
    {
        // The token is incomplete: a Backspace deleted the Space before it (decision of 2026-12-01).
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Tap(KeyKind.Backspace), .. Typing.Stream(Layouts.Us, "cd")]);
        Assert.True(buffer.Current.IsIncomplete);

        _resetTriggers[trigger](buffer);
        Apply(buffer, Typing.Stream(Layouts.Us, "ef"));

        AssertKeys("ef", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
    }

    [Theory]
    [MemberData(nameof(ModifierKeys))]
    public void AModifierKeyPressedAlone_ChangesNothing(KeyKind modifier)
    {
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "cd")]);

        Apply(buffer, Typing.Tap(modifier));

        AssertKeys("cd", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
        AssertPreviousToken(buffer, "ab", BoundaryKind.Space);
    }

    [Theory]
    [MemberData(nameof(Boundaries))]
    public void AWordBoundary_EndsTheToken_WhichBecomesThePreviousOne_WithTheBoundarysKind(KeyKind boundaryKey, BoundaryKind boundary)
    {
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(boundaryKey)]);

        Assert.True(buffer.Current.Keys.IsEmpty);
        AssertPreviousToken(buffer, "ab", boundary);
    }

    [Theory]
    [MemberData(nameof(Boundaries))]
    public void AHeldBoundary_EndsTheToken_Too(KeyKind boundaryKey, BoundaryKind boundary)
    {
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "abc"), Typing.Held(boundaryKey, epoch: 1)]);

        Assert.True(buffer.Current.Keys.IsEmpty);
        AssertPreviousToken(buffer, "abc", boundary);
    }

    [Fact]
    public void ThePreviousToken_StaysWhileTheNextOneIsTypedAndEdited()
    {
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "cde"), .. Typing.Tap(KeyKind.Backspace)]);

        AssertKeys("cd", buffer.Current.Keys);
        AssertPreviousToken(buffer, "ab", BoundaryKind.Space);
    }

    [Fact]
    public void TheNextBoundary_MakesTheTokenAfterItThePreviousOne()
    {
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "cd"), .. Typing.Tap(KeyKind.Enter)]);

        AssertPreviousToken(buffer, "cd", BoundaryKind.Enter);
    }

    [Fact]
    public void TheTokensBeforeThePreviousOne_AreKept_TheNearestThreeFirst()
    {
        // ADR-0057: the previous token and three more make a short-word run of four.
        TokenBuffer buffer = Focused();
        foreach (string token in new[] { "a", "bc", "d", "ef", "g" })
        {
            Apply(buffer, Typing.Stream(Layouts.Us, token));
            Apply(buffer, Typing.Tap(KeyKind.Space));
        }

        AssertPreviousToken(buffer, "g", BoundaryKind.Space);
        Assert.Equal(["ef", "d", "bc"], Earlier(buffer));
    }

    [Theory]
    [InlineData(KeyKind.Enter)]
    [InlineData(KeyKind.Tab)]
    [InlineData(KeyKind.Space)]
    public void AnotherBoundaryThanOneSpace_DropsTheTokensBeforeIt(KeyKind between)
    {
        // a, then Enter, Tab or a second Space, b and c: only b is before c, the previous token.
        TokenBuffer buffer = Focused();
        Apply(buffer, Typing.Stream(Layouts.Us, "a"));
        if (between == KeyKind.Space)
        {
            Apply(buffer, Typing.Tap(KeyKind.Space));
        }

        Apply(buffer, Typing.Tap(between));
        Apply(buffer, Typing.Stream(Layouts.Us, "b"));
        Apply(buffer, Typing.Tap(KeyKind.Space));
        Apply(buffer, Typing.Stream(Layouts.Us, "c"));
        Apply(buffer, Typing.Tap(KeyKind.Space));

        Assert.Equal(["b"], Earlier(buffer));
    }

    [Theory]
    [InlineData(KeyKind.Navigation)]
    [InlineData(KeyKind.Backspace)]
    public void WhatDropsThePreviousToken_DropsTheTokensBeforeItToo(KeyKind key)
    {
        TokenBuffer buffer = Focused();
        foreach (string token in new[] { "a", "b", "c" })
        {
            Apply(buffer, Typing.Stream(Layouts.Us, token));
            Apply(buffer, Typing.Tap(KeyKind.Space));
        }

        Apply(buffer, Typing.Tap(key));

        AssertNoPreviousToken(buffer);
        Assert.Empty(Earlier(buffer));
    }

    [Fact]
    public void ARestoredBuffer_HasTheTokensBeforeThePreviousOneAgain()
    {
        TokenBuffer buffer = Focused();
        Apply(buffer, Typing.Stream(Layouts.Us, "a"));
        Apply(buffer, Typing.Tap(KeyKind.Space));
        Apply(buffer, Typing.Stream(Layouts.Us, "b"));
        Apply(buffer, Typing.Tap(KeyKind.Space));
        Apply(buffer, Typing.Stream(Layouts.Us, "c"));
        TokenBuffer.Saved saved = buffer.Save();
        Apply(buffer, Typing.Tap(KeyKind.Space));
        Apply(buffer, Typing.Tap(KeyKind.Navigation));

        buffer.Restore(saved, undone: false);

        AssertPreviousToken(buffer, "b", BoundaryKind.Space);
        Assert.Equal(["a"], Earlier(buffer));
    }

    [Fact]
    public void TwoBoundariesInARow_LeaveAnEmptyPreviousToken()
    {
        // Only a single boundary may separate a short word from the next one (ADR-0006).
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Tap(KeyKind.Space)]);

        AssertPreviousToken(buffer, string.Empty, BoundaryKind.Space);
        Assert.Empty(Earlier(buffer));
    }

    [Fact]
    public void AShortcutOnABoundaryKey_IsNoBoundary_ItResets()
    {
        // Ctrl+Space is a shortcut: a buffer reset trigger, never a word boundary (ticket 012).
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "cd"), .. Typing.Tap(KeyKind.Space, ModifierState.Ctrl)]);

        Assert.True(buffer.Current.Keys.IsEmpty);
        AssertNoPreviousToken(buffer);
    }

    [Fact]
    public void TakingBackEveryKeyOfTheToken_KeepsItComplete_AndThePreviousTokenToo()
    {
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "cd"), .. Typing.Tap(KeyKind.Backspace), .. Typing.Tap(KeyKind.Backspace), .. Typing.Stream(Layouts.Us, "e")]);

        AssertKeys("e", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
        AssertPreviousToken(buffer, "ab", BoundaryKind.Space);
    }

    [Fact]
    public void ABackspaceWithNoKeyToTakeBack_LeavesTheTokenIncomplete_AndDropsThePreviousOne()
    {
        // The Backspace deletes the Space, so cd joins ab on the screen: abcd (decision of 2026-12-01).
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Tap(KeyKind.Backspace), .. Typing.Stream(Layouts.Us, "cd")]);

        AssertKeys("cd", buffer.Current.Keys);
        Assert.True(buffer.Current.IsIncomplete);
        AssertNoPreviousToken(buffer);
    }

    [Fact]
    public void AnUndoRequestWithNoKeyToTakeBack_LeavesTheTokenIncomplete_AndDropsThePreviousOne()
    {
        // Released by the engine with its Backspace (no undo window before ticket 027), it deletes the Space.
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "abc"), Typing.Held(KeyKind.Space, epoch: 1), new UndoRequested(Typing.Press(KeyKind.Backspace), new GateEpoch(2)), .. Typing.Stream(Layouts.Us, "d")]);

        AssertKeys("d", buffer.Current.Keys);
        Assert.True(buffer.Current.IsIncomplete);
        AssertNoPreviousToken(buffer);
    }

    [Fact]
    public void AfterAPartlyInsertedPlan_ThePreviousTokenIsForgotten_AndTheTokenBeingTypedKept()
    {
        // The plan of ab's boundary reached the target in part (ticket 026): the text before the caret is unknown.
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), Typing.Held(KeyKind.Space, epoch: 1)]);

        buffer.ForgetPrevious();
        Apply(buffer, Typing.Stream(Layouts.Us, "cd"));

        AssertNoPreviousToken(buffer);
        AssertKeys("cd", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
    }

    [Fact]
    public void AfterAFault_TheBufferHoldsNothing_AndTheTokenAfterItIsIncomplete()
    {
        // The buffer may not reflect the text after a fault (decision of 2026-12-04); the token after the next boundary
        // is complete again.
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), Typing.Held(KeyKind.Space, epoch: 1), .. Typing.Stream(Layouts.Us, "cd")]);

        buffer.ResetAfterFault();
        Apply(buffer, Typing.Stream(Layouts.Us, "ef"));

        AssertKeys("ef", buffer.Current.Keys);
        Assert.True(buffer.Current.IsIncomplete);
        AssertNoPreviousToken(buffer);
        Apply(buffer, [.. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "gh")]);
        Assert.True(buffer.Previous.IsIncomplete);
        Assert.False(buffer.Current.IsIncomplete);
    }

    [Fact]
    public void ATokenMarkedManual_StaysManualAtItsBoundary_TheTokenAfterItIsNot()
    {
        // A manual conversion of the token being typed (ticket 028): it is never decided automatically, at its boundary
        // either; nor is a previous token converted manually.
        TokenBuffer buffer = Focused();
        Apply(buffer, Typing.Stream(Layouts.Us, "ab"));

        buffer.MarkManual(previous: false);
        buffer.MarkLabelled(previous: false);
        Assert.True(buffer.Current.IsManual);
        Assert.True(buffer.Current.IsLabelled);
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "c"), Typing.Held(KeyKind.Space, epoch: 1), .. Typing.Stream(Layouts.Us, "d")]);

        Assert.True(buffer.Previous.IsManual);
        Assert.True(buffer.Previous.IsLabelled);
        Assert.False(buffer.Current.IsManual);
        Assert.False(buffer.Current.IsLabelled);
        Apply(buffer, Typing.Tap(KeyKind.Space));
        Assert.False(buffer.Previous.IsManual);
        Assert.False(buffer.Previous.IsLabelled);

        buffer.MarkManual(previous: true);
        buffer.MarkLabelled(previous: true);
        Assert.True(buffer.Previous.IsManual);
        Assert.True(buffer.Previous.IsLabelled);
        Assert.False(buffer.Current.IsManual);
    }

    [Fact]
    public void AResetTrigger_DropsTheMarks()
    {
        TokenBuffer buffer = Focused();
        Apply(buffer, Typing.Stream(Layouts.Us, "ab"));
        buffer.MarkManual(previous: false);
        buffer.MarkLabelled(previous: false);

        buffer.Apply(new MouseDown());
        Apply(buffer, Typing.Stream(Layouts.Us, "cd"));

        Assert.False(buffer.Current.IsManual);
        Assert.False(buffer.Current.IsLabelled);
    }

    [Fact]
    public void AfterAManualConversionOfTheCurrentTokenIsForgotten_TheBufferHoldsNothing_AndTheTokenAfterItIsIncomplete()
    {
        // The layout switch of a manual conversion was not confirmed (ticket 028; decision of 2026-12-04): the keys no longer
        // render as the text on screen, and no previous token may be reached across it.
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), Typing.Held(KeyKind.Space, epoch: 1), .. Typing.Stream(Layouts.Us, "cd")]);

        buffer.ForgetCurrent();
        Apply(buffer, Typing.Stream(Layouts.Us, "ef"));

        AssertKeys("ef", buffer.Current.Keys);
        Assert.True(buffer.Current.IsIncomplete);
        AssertNoPreviousToken(buffer);
    }

    [Fact]
    public void AnIncompleteToken_EndsAtTheNextBoundary_TheTokenAfterItIsComplete()
    {
        TokenBuffer buffer = Focused();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Tap(KeyKind.Backspace), .. Typing.Stream(Layouts.Us, "cd"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "ef")]);

        AssertKeys("ef", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
        AssertPreviousToken(buffer, "cd", BoundaryKind.Space);
        Assert.True(buffer.Previous.IsIncomplete);
    }

    [Fact]
    public void NothingIsBuffered_BeforeTheFocusIsClassified_AndTheTokenIsIncomplete()
    {
        var buffer = new TokenBuffer();

        Apply(buffer, Typing.Stream(Layouts.Us, "ab"));

        Assert.True(buffer.Current.Keys.IsEmpty);
        Assert.True(buffer.Current.IsIncomplete);
    }

    [Fact]
    public void KeysTypedBeforeTheFocusIsClassified_LeaveTheRestOfTheirTokenIncomplete()
    {
        var buffer = new TokenBuffer();
        Apply(buffer, Typing.Stream(Layouts.Us, "ab"));

        buffer.Apply(FocusSnapshots.TextField);
        Apply(buffer, Typing.Stream(Layouts.Us, "cd"));

        AssertKeys("cd", buffer.Current.Keys);
        Assert.True(buffer.Current.IsIncomplete);

        // The token after the next boundary is complete.
        Apply(buffer, [.. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "ef")]);
        Assert.False(buffer.Current.IsIncomplete);
        Assert.True(buffer.Previous.IsIncomplete);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADeletedPreviousToken_LeavesACompleteToken_OnlyWhereItWasCompleteItself(bool previousIncomplete)
    {
        // ADR-0043: the Space and two letters, the length of the previous token on screen, are deleted.
        TokenBuffer buffer = Focused();
        if (previousIncomplete)
        {
            Apply(buffer, Typing.Tap(KeyKind.Backspace));
        }

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space)]);
        buffer.ShowPrevious("ab");
        Apply(buffer, [.. Typing.Tap(KeyKind.Backspace), .. Typing.Tap(KeyKind.Backspace), .. Typing.Tap(KeyKind.Backspace), .. Typing.Stream(Layouts.Us, "cd")]);

        Assert.Equal(previousIncomplete, buffer.Current.IsIncomplete);
        Assert.True(buffer.Current.FollowsDeletion);
    }

    [Fact]
    public void APreviousTokenMarkedComplete_IsProvedToo()
    {
        // The text right before it was read (ADR-0045): the token typed once it is deleted stands where it did.
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "a"), .. Typing.Tap(KeyKind.Space)]);
        buffer.ShowPrevious("a");

        buffer.MarkPreviousComplete();
        Apply(buffer, [.. Typing.Tap(KeyKind.Backspace), .. Typing.Tap(KeyKind.Backspace), .. Typing.Stream(Layouts.Us, "b")]);

        Assert.False(buffer.Current.IsIncomplete);
        Assert.False(buffer.Current.IsUnproved);
    }

    [Fact]
    public void APreviousTextWithASurrogatePair_IsNotCounted()
    {
        // Applications delete such a character with one Backspace or two (ticket 029).
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "a"), .. Typing.Tap(KeyKind.Space)]);
        buffer.ShowPrevious("\U0001F600");
        Apply(buffer, [.. Typing.Tap(KeyKind.Backspace), .. Typing.Tap(KeyKind.Backspace), .. Typing.Tap(KeyKind.Backspace), .. Typing.Stream(Layouts.Us, "cd")]);

        Assert.True(buffer.Current.IsIncomplete);
    }

    [Fact]
    public void AFocusClassifiedBeforeAnyKeyOfTheToken_StartsACompleteToken()
    {
        var buffer = new TokenBuffer();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space)]);

        buffer.Apply(FocusSnapshots.TextField);
        Apply(buffer, Typing.Stream(Layouts.Us, "cd"));

        AssertKeys("cd", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
    }

    [Fact]
    public void InAPasswordField_NothingIsBuffered()
    {
        var buffer = new TokenBuffer();
        buffer.Apply(FocusSnapshots.PasswordField);

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "cd")]);

        Assert.True(buffer.Current.Keys.IsEmpty);
        Assert.True(buffer.Current.IsIncomplete);
        Assert.True(buffer.Previous.Keys.IsEmpty);
    }

    [Fact]
    public void AFieldFoundToBeAPasswordField_DropsWhatWasBuffered()
    {
        TokenBuffer buffer = Focused(FocusSnapshots.Field("field", PasswordStatus.Unknown));
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "cd")]);

        buffer.Apply(FocusSnapshots.Field("field", PasswordStatus.Password));

        Assert.True(buffer.Current.Keys.IsEmpty);
        Assert.True(buffer.Current.IsIncomplete);
        AssertNoPreviousToken(buffer);
    }

    [Fact]
    public void WhereTheEngineForbidsBuffering_NothingIsBuffered_AndWhatWasIsDropped()
    {
        // An excluded application or an elevated window (ticket 031): the field itself is no password field.
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "cd")]);

        buffer.Apply(FocusSnapshots.TextField, mayBuffer: false);
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ef"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "gh")]);

        // As in a password field.
        Assert.True(buffer.Current.Keys.IsEmpty);
        Assert.True(buffer.Current.IsIncomplete);
        Assert.True(buffer.Previous.Keys.IsEmpty);
    }

    [Fact]
    public void AFieldWithAnUnknownPasswordStatus_IsBuffered()
    {
        // Manual conversion still works there (ADR-0024).
        TokenBuffer buffer = Focused(FocusSnapshots.UnknownField);

        Apply(buffer, Typing.Stream(Layouts.Us, "ab"));

        AssertKeys("ab", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
    }

    [Fact]
    public void AFocusChangeBetweenTokens_StartsACompleteToken()
    {
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space)]);

        buffer.Apply(FocusSnapshots.OtherTextField);
        Apply(buffer, Typing.Stream(Layouts.Us, "cd"));

        AssertKeys("cd", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
        AssertNoPreviousToken(buffer);
    }

    [Fact]
    public void AFocusChangeInTheMiddleOfAToken_LeavesTheRestOfItIncomplete()
    {
        // Some of ab may have reached the new focus before its snapshot came (decision of 2026-12-01).
        TokenBuffer buffer = Focused();
        Apply(buffer, Typing.Stream(Layouts.Us, "ab"));

        buffer.Apply(FocusSnapshots.OtherTextField);
        Apply(buffer, Typing.Stream(Layouts.Us, "cd"));

        AssertKeys("cd", buffer.Current.Keys);
        Assert.True(buffer.Current.IsIncomplete);
    }

    [Fact]
    public void TheUsersLayoutSwitchBetweenTokens_StartsACompleteToken()
    {
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space)]);

        buffer.Apply(new LayoutChanged(Layouts.Russian.Id, IsUserInitiated: true));
        Apply(buffer, Typing.Stream(Layouts.Us, "cd"));

        AssertKeys("cd", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
        Assert.False(buffer.Current.IsUnproved); // The switch moves no caret (ADR-0045).
        AssertNoPreviousToken(buffer);
    }

    [Fact]
    public void TheUsersLayoutSwitchInTheMiddleOfAToken_LeavesTheRestOfItIncomplete()
    {
        // Windows switches after the hotkey, and the platform sees the switch only then: keys of ab may have been typed
        // after it, in the new layout (decision of 2026-12-11, ticket 073).
        TokenBuffer buffer = Focused();
        Apply(buffer, Typing.Stream(Layouts.Us, "ab"));

        buffer.Apply(new LayoutChanged(Layouts.Russian.Id, IsUserInitiated: true));
        Apply(buffer, Typing.Stream(Layouts.Us, "cd"));

        AssertKeys("cd", buffer.Current.Keys);
        Assert.True(buffer.Current.IsIncomplete);
        AssertNoPreviousToken(buffer);
    }

    [Fact]
    public void TheUsersLayoutSwitchAfterAnIncompleteTokenWasEmptied_LeavesTheRestOfItIncomplete()
    {
        // A Backspace deleted the Space before cd, which then took both keys back: the text before the caret is still
        // one the buffer never saw.
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Tap(KeyKind.Backspace), .. Typing.Stream(Layouts.Us, "c"), .. Typing.Tap(KeyKind.Backspace)]);

        buffer.Apply(new LayoutChanged(Layouts.Russian.Id, IsUserInitiated: true));
        Apply(buffer, Typing.Stream(Layouts.Us, "d"));

        Assert.True(buffer.Current.IsIncomplete);
    }

    [Fact]
    public void TheEnginesOwnLayoutSwitchInTheMiddleOfAToken_ChangesNothing()
    {
        TokenBuffer buffer = Focused();
        Apply(buffer, Typing.Stream(Layouts.Us, "ab"));

        buffer.Apply(new LayoutChanged(Layouts.Russian.Id, IsUserInitiated: false));
        Apply(buffer, Typing.Stream(Layouts.Us, "cd"));

        AssertKeys("abcd", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
    }

    [Fact]
    public void AFocusThatIsNoLongerClassified_StopsTheBuffering()
    {
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space)]);

        buffer.Apply(default(FocusSnapshot));
        Apply(buffer, Typing.Stream(Layouts.Us, "cd"));

        Assert.True(buffer.Current.Keys.IsEmpty);
        Assert.True(buffer.Current.IsIncomplete);
        AssertNoPreviousToken(buffer);
    }

    [Fact]
    public void ANewSnapshotOfTheSameFocus_ChangesNothing()
    {
        TokenBuffer buffer = Focused();
        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ab"), .. Typing.Tap(KeyKind.Space), .. Typing.Stream(Layouts.Us, "cd")]);

        buffer.Apply(FocusSnapshots.TextField with { CanReadText = false, CanReadSelection = false });

        AssertKeys("cd", buffer.Current.Keys);
        Assert.False(buffer.Current.IsIncomplete);
        AssertPreviousToken(buffer, "ab", BoundaryKind.Space);
    }

    /// <summary>A buffer for a classified text field that is no password field, or for the snapshot given.</summary>
    private static TokenBuffer Focused(FocusSnapshot? focus = null)
    {
        var buffer = new TokenBuffer();
        buffer.Apply(focus ?? FocusSnapshots.TextField);
        return buffer;
    }

    private static void Apply(TokenBuffer buffer, IEnumerable<InputEvent> events)
    {
        foreach (InputEvent inputEvent in events)
        {
            buffer.Apply(inputEvent);
        }
    }

    /// <summary>Asserts that the keys are those that type a text on US (what a key types: its position and modifiers).</summary>
    private static void AssertKeys(string typedOnUs, ReadOnlySpan<Keystroke> keys) =>
        Assert.Equal(Typing.Keys(Layouts.Us, typedOnUs).Select(KeyOf), keys.ToArray().Select(KeyOf));

    private static void AssertPreviousToken(TokenBuffer buffer, string typedOnUs, BoundaryKind boundary)
    {
        AssertKeys(typedOnUs, buffer.Previous.Keys);
        Assert.Equal(boundary, buffer.Previous.Boundary);
    }

    private static void AssertNoPreviousToken(TokenBuffer buffer)
    {
        Assert.True(buffer.Previous.Keys.IsEmpty);
        Assert.Equal(BoundaryKind.None, buffer.Previous.Boundary);
        Assert.False(buffer.Previous.IsIncomplete);
    }

    /// <summary>The tokens before the previous one, the nearest first, as US types them.</summary>
    private static IEnumerable<string?> Earlier(TokenBuffer buffer) =>
        buffer.Save().Earlier.Select(token => Rendering.Render(token.Token.Keys, Layouts.Us.Map));

    private static (ScanCode Code, ModifierState Modifiers) KeyOf(Keystroke keystroke) => (keystroke.Code, keystroke.Modifiers);
}
