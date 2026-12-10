using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The focus snapshot from its facts (ticket 070): the password status by ADR-0024 and ADR-0033 (positive evidence only),
/// the capabilities by spike 016, the identity from the focus window and the element's runtime id.
/// </summary>
public sealed class FocusClassificationTests
{
    private const int Edit = 50004;
    private const int Document = 50030;
    private const int Pane = 50033;
    private const int Window = 50032;
    private const int TreeItem = 50024;

    /// <summary>MSAA <c>STATE_SYSTEM_READONLY</c>.</summary>
    private const int ReadOnlyState = 0x40;

    private static readonly Win32Focus _window = new(0x1000, 0x2000, FocusWindowKind.Other, HasPasswordStyle: false, "app.exe", IsElevated: false);

    /// <summary>A text input as spike 016 found them: keyboard focus, an edit control with the text pattern, not read-only.</summary>
    private static readonly FocusedElement _field = new(
        [42, 0x2000], Edit, HasKeyboardFocus: true, IsPassword: false, HasTextPattern: true, TextSelection: 1,
        ValueIsReadOnly: false, LegacyState: 0, ClassName: string.Empty);

    [Fact]
    public void FromElement_OfAResolvedElement_IsNotPassword_AndCanReadTextAndSelection()
    {
        FocusSnapshot snapshot = FocusClassification.FromElement(_window, _field);

        Assert.Equal(PasswordStatus.NotPassword, snapshot.PasswordStatus);
        Assert.True(snapshot.CanReadText);
        Assert.True(snapshot.CanReadSelection);
        Assert.Equal("app.exe", snapshot.ProcessName);
        Assert.False(snapshot.IsElevated);
    }

    [Fact]
    public void FromElement_IsPassword_IsAPasswordField()
    {
        FocusSnapshot snapshot = FocusClassification.FromElement(_window, _field with { IsPassword = true });

        Assert.Equal(PasswordStatus.Password, snapshot.PasswordStatus);
    }

    [Fact]
    public void FromElement_IsPassword_IsAPasswordField_EvenWhereTheElementIsNotResolved()
    {
        FocusSnapshot snapshot = FocusClassification.FromElement(_window, _field with { IsPassword = true, HasKeyboardFocus = false });

        Assert.Equal(PasswordStatus.Password, snapshot.PasswordStatus);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PasswordStyle_OnAnEditControl_IsAPasswordField_WhateverUiaSays(bool richEdit)
    {
        Win32Focus edit = _window with { Kind = richEdit ? FocusWindowKind.RichEdit : FocusWindowKind.Edit, HasPasswordStyle = true };

        Assert.Equal(PasswordStatus.Password, FocusClassification.FromElement(edit, _field).PasswordStatus);
        Assert.Equal(PasswordStatus.Password, FocusClassification.FromWindow(edit).PasswordStatus);
    }

    [Fact]
    public void PasswordStyle_OnAWindowThatIsNoEditControl_IsNoEvidence()
    {
        // ES_PASSWORD's bit means something else in other window classes (a button's style, for one).
        Win32Focus other = _window with { HasPasswordStyle = true };

        Assert.Equal(PasswordStatus.NotPassword, FocusClassification.FromElement(other, _field).PasswordStatus);
        Assert.Equal(PasswordStatus.Unknown, FocusClassification.FromWindow(other).PasswordStatus);
    }

    [Fact]
    public void AStandardEditControlWithoutPasswordStyle_IsNotPassword_FromWin32Alone()
    {
        Win32Focus edit = _window with { Kind = FocusWindowKind.Edit };

        FocusSnapshot snapshot = FocusClassification.FromWindow(edit);

        Assert.Equal(PasswordStatus.NotPassword, snapshot.PasswordStatus);
        Assert.False(snapshot.CanReadText);
        Assert.False(snapshot.CanReadSelection);
    }

    [Fact]
    public void AStandardEditControlWithoutPasswordStyle_IsNotPassword_WhateverElementUiaNames()
    {
        Win32Focus edit = _window with { Kind = FocusWindowKind.Edit };

        FocusSnapshot snapshot = FocusClassification.FromElement(edit, _field with { HasKeyboardFocus = false });

        Assert.Equal(PasswordStatus.NotPassword, snapshot.PasswordStatus);
    }

    [Fact]
    public void ARichEditControlWithoutPasswordStyle_IsNoEvidence_FromWin32Alone()
    {
        Assert.Equal(PasswordStatus.Unknown, FocusClassification.FromWindow(_window with { Kind = FocusWindowKind.RichEdit }).PasswordStatus);
    }

    [Fact]
    public void FromWindow_OfAnyOtherWindow_IsUnknown_WithoutCapabilities()
    {
        FocusSnapshot snapshot = FocusClassification.FromWindow(_window);

        Assert.Equal(PasswordStatus.Unknown, snapshot.PasswordStatus);
        Assert.False(snapshot.CanReadText);
        Assert.False(snapshot.CanReadSelection);
        Assert.NotEqual(default, snapshot.Id);
        Assert.Equal("app.exe", snapshot.ProcessName);
    }

    [Fact]
    public void FromWindow_WithoutAForegroundWindow_IsTheDefaultSnapshot()
    {
        Assert.Equal(default, FocusClassification.FromWindow(Win32Focus.None));
    }

    [Fact]
    public void Elevation_IsReported_WhetherOrNotUiaAnswered()
    {
        Win32Focus elevated = _window with { IsElevated = true };

        Assert.True(FocusClassification.FromWindow(elevated).IsElevated);
        Assert.True(FocusClassification.FromElement(elevated, _field).IsElevated);
    }

    [Fact]
    public void AnElementWithoutTheKeyboardFocus_IsUnknown_AndReadsNothing()
    {
        // Chromium and Electron answer the first query with their window's pane (spike 016).
        FocusSnapshot snapshot = FocusClassification.FromElement(_window, _field with { HasKeyboardFocus = false });

        Assert.Equal(PasswordStatus.Unknown, snapshot.PasswordStatus);
        Assert.False(snapshot.CanReadText);
    }

    [Fact]
    public void AReadOnlyDocument_IsUnknown_AndReadsNothing()
    {
        // Firefox's page document after its accessibility starts, also for a focused password field (ADR-0033).
        FocusedElement document = _field with { ControlType = Document, ValueIsReadOnly = true, LegacyState = ReadOnlyState };

        FocusSnapshot snapshot = FocusClassification.FromElement(_window, document);

        Assert.Equal(PasswordStatus.Unknown, snapshot.PasswordStatus);
        Assert.False(snapshot.CanReadText);
    }

    [Fact]
    public void AnEditableDocument_IsNotPassword_EvenWithoutTheTextPattern()
    {
        FocusedElement document = _field with { ControlType = Document, HasTextPattern = false, TextSelection = 0 };

        Assert.Equal(PasswordStatus.NotPassword, FocusClassification.FromElement(_window, document).PasswordStatus);
    }

    [Fact]
    public void AnyControlWithTheTextPattern_CanBeResolved()
    {
        // Windows Terminal's control is a Text control (spike 016).
        FocusedElement terminal = _field with { ControlType = 50020, ValueIsReadOnly = null, LegacyState = 0, ClassName = "TermControl" };

        Assert.Equal(PasswordStatus.NotPassword, FocusClassification.FromElement(_window, terminal).PasswordStatus);
    }

    [Fact]
    public void AnEditControlWithoutTheTextPattern_CanBeResolved_ButReadsNothing()
    {
        FocusedElement edit = _field with { HasTextPattern = false, TextSelection = 0 };

        FocusSnapshot snapshot = FocusClassification.FromElement(_window, edit);

        Assert.Equal(PasswordStatus.NotPassword, snapshot.PasswordStatus);
        Assert.False(snapshot.CanReadText);
        Assert.False(snapshot.CanReadSelection);
    }

    [Theory]
    [InlineData(Pane)]
    [InlineData(Window)]
    [InlineData(TreeItem)]
    public void AControlThatIsNoTextInput_IsUnknown(int controlType)
    {
        // A Swing frame, a custom window, a tree item with a value pattern (spike 016).
        FocusedElement other = _field with { ControlType = controlType, HasTextPattern = false, TextSelection = 0 };

        FocusSnapshot snapshot = FocusClassification.FromElement(_window, other);

        Assert.Equal(PasswordStatus.Unknown, snapshot.PasswordStatus);
        Assert.False(snapshot.CanReadText);
        Assert.False(snapshot.CanReadSelection);
    }

    [Fact]
    public void WithoutTheValuePattern_TheMsaaReadOnlyStateDecides()
    {
        FocusedElement writable = _field with { ValueIsReadOnly = null, LegacyState = 0 };
        FocusedElement readOnly = _field with { ValueIsReadOnly = null, LegacyState = ReadOnlyState };

        Assert.Equal(PasswordStatus.NotPassword, FocusClassification.FromElement(_window, writable).PasswordStatus);
        Assert.Equal(PasswordStatus.Unknown, FocusClassification.FromElement(_window, readOnly).PasswordStatus);
    }

    [Fact]
    public void WithoutTheValuePatternAndTheMsaaState_WhetherItIsReadOnlyIsUnknown_SoTheElementIsNotResolved()
    {
        FocusedElement unknown = _field with { ValueIsReadOnly = null, LegacyState = null };

        Assert.Equal(PasswordStatus.Unknown, FocusClassification.FromElement(_window, unknown).PasswordStatus);
    }

    [Fact]
    public void TheValuePatternDecides_WhereBothAreThere()
    {
        FocusedElement writable = _field with { ValueIsReadOnly = false, LegacyState = ReadOnlyState };

        Assert.Equal(PasswordStatus.NotPassword, FocusClassification.FromElement(_window, writable).PasswordStatus);
    }

    [Fact]
    public void ATextPatternWithoutSelection_CannotReadTheSelection()
    {
        FocusSnapshot snapshot = FocusClassification.FromElement(_window, _field with { TextSelection = 0 });

        Assert.True(snapshot.CanReadText);
        Assert.False(snapshot.CanReadSelection);
    }

    [Fact]
    public void AConsole_CannotReadTheSelection_ItIsTheBuffersNotTheInputLines()
    {
        FocusSnapshot conhost = FocusClassification.FromElement(_window with { Kind = FocusWindowKind.Console }, _field with { ControlType = Document });
        FocusSnapshot terminal = FocusClassification.FromElement(_window, _field with { ControlType = 50020, ClassName = "TermControl" });

        Assert.True(conhost.CanReadText);
        Assert.False(conhost.CanReadSelection);
        Assert.True(terminal.CanReadText);
        Assert.False(terminal.CanReadSelection);
    }

    [Fact]
    public void TheId_IsTheSameForTheSameElement_AndDiffersForAnotherElementOrWindow()
    {
        FocusContextId id = FocusClassification.FromElement(_window, _field).Id;

        Assert.Equal(id, FocusClassification.FromElement(_window, _field with { RuntimeId = [42, 0x2000] }).Id);
        Assert.NotEqual(id, FocusClassification.FromElement(_window, _field with { RuntimeId = [42, 0x2001] }).Id);
        Assert.NotEqual(id, FocusClassification.FromElement(_window with { FocusWindow = 0x2001 }, _field).Id);
        Assert.NotEqual(id, FocusClassification.FromWindow(_window).Id);
    }

    [Fact]
    public void TheId_OfAnElementWithoutARuntimeId_IsTheWindows()
    {
        Assert.Equal(FocusClassification.FromWindow(_window).Id, FocusClassification.FromElement(_window, _field with { RuntimeId = [] }).Id);
    }

    [Fact]
    public void TheWindowId_DiffersPerFocusWindow()
    {
        Assert.NotEqual(FocusClassification.FromWindow(_window).Id, FocusClassification.FromWindow(_window with { FocusWindow = 0x3000 }).Id);
    }
}
