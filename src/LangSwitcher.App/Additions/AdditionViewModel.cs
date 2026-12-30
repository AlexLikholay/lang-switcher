using CommunityToolkit.Mvvm.Input;
using LangSwitcher.App.Localization;
using LangSwitcher.App.Settings;
using LangSwitcher.Core;

namespace LangSwitcher.App.Additions;

/// <summary>
/// The view model of the addition window (CONTEXT: word addition; ADR-0073, ticket 115): what became of the selected word, or
/// the question which language it is of. It asks to be closed after a while, or once the user answered. It holds typed content
/// only while the window is open.
/// </summary>
internal sealed class AdditionViewModel : IDisposable
{
    /// <summary>How long the window says what became of the word.</summary>
    internal static readonly TimeSpan ResultDuration = TimeSpan.FromSeconds(4);

    /// <summary>How long the window waits for the word's language; then nothing is added.</summary>
    internal static readonly TimeSpan QuestionDuration = TimeSpan.FromSeconds(15);

    private readonly ITimer _closes;

    /// <summary>Creates the view model on the UI thread.</summary>
    /// <param name="addition">What the engine published.</param>
    /// <param name="texts">The UI's texts.</param>
    /// <param name="answer">Adds the word to the language chosen.</param>
    /// <param name="post">Runs work on the UI thread, later; called from any thread.</param>
    /// <param name="time">The clock the window closes by.</param>
    internal AdditionViewModel(WordAddition addition, UiTexts texts, Action<string> answer, Action<Action> post, TimeProvider time)
    {
        IsQuestion = addition.Outcome == WordAdditionOutcome.LanguageNeeded;
        TitleText = texts[TextKey.AppName];
        bool isAskedAgain = IsQuestion && addition.AddedBefore.Count > 0;
        Text = texts.Format(
            isAskedAgain ? TextKey.AdditionAskedAgain : KeyOf(addition.Outcome),
            addition.Word,
            string.Join(", ", (isAskedAgain ? addition.AddedBefore : addition.Languages).Select(GeneralPage.OwnName)));
        CancelText = texts[TextKey.AdditionCancel];
        CancelCommand = new RelayCommand(Close);
        Choices = IsQuestion
            ? [.. addition.Languages.Select(language => new AdditionChoice(GeneralPage.OwnName(language), new RelayCommand(() =>
            {
                Close();
                answer(language);
            })))]
            : [];
        _closes = time.CreateTimer(_ => post(Close), state: null, IsQuestion ? QuestionDuration : ResultDuration, Timeout.InfiniteTimeSpan);
    }

    /// <summary>The window is to close; raised on the UI thread.</summary>
    internal event EventHandler? CloseRequested;

    /// <summary>The window's title.</summary>
    public string TitleText { get; }

    /// <summary>What the window says.</summary>
    public string Text { get; }

    /// <summary>Whether the window asks for the word's language.</summary>
    public bool IsQuestion { get; }

    /// <summary>The languages to choose from; empty where nothing is asked.</summary>
    public IReadOnlyList<AdditionChoice> Choices { get; }

    /// <summary>The caption of <see cref="CancelCommand"/>.</summary>
    public string CancelText { get; }

    /// <summary>Closes the window without an answer: nothing is added.</summary>
    public IRelayCommand CancelCommand { get; }

    /// <summary>The window is closed: its time ends.</summary>
    public void Dispose() => _closes.Dispose();

    private static TextKey KeyOf(WordAdditionOutcome outcome) => outcome switch
    {
        WordAdditionOutcome.Added => TextKey.AdditionAdded,
        WordAdditionOutcome.LanguageNeeded => TextKey.AdditionLanguageNeeded,
        WordAdditionOutcome.AlreadyAdded => TextKey.AdditionAlreadyAdded,
        WordAdditionOutcome.NothingSelected => TextKey.AdditionNothingSelected,
        WordAdditionOutcome.SeveralWords => TextKey.AdditionSeveralWords,
        WordAdditionOutcome.NoWord => TextKey.AdditionNoWord,
        WordAdditionOutcome.NoLastWord => TextKey.AdditionNoLastWord,
        WordAdditionOutcome.NotAllowedHere => TextKey.AdditionNotAllowedHere,
        _ => TextKey.AdditionNotReadable,
    };

    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);
}

/// <summary>A language the user may choose for a word.</summary>
/// <param name="Text">The language's own name.</param>
/// <param name="Command">Adds the word to it.</param>
internal sealed record AdditionChoice(string Text, IRelayCommand Command);
