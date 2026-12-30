using System.Collections.Concurrent;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LangSwitcher.App.Additions;
using LangSwitcher.App.Localization;
using LangSwitcher.App.Tests.Tray;
using LangSwitcher.Core;
using LangSwitcher.UserData;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.App.Tests.Additions;

/// <summary>
/// The addition window (ADR-0073, ticket 115): what it says of a word addition, the languages it asks for, and when it closes;
/// the view model on a clock of the test's, the XAML on Avalonia's headless platform.
/// </summary>
public sealed class AdditionWindowTests(TrayUiFixture ui)
{
    private static readonly WordAddition _question = new(WordAdditionOutcome.LanguageNeeded, "кава", ["ru", "uk"]);

    private readonly FakeTimeProvider _time = new();
    private readonly ConcurrentQueue<Action> _posted = new();
    private readonly List<string> _answers = [];

    [Theory]
    [InlineData(WordAdditionOutcome.Added, "“kubectl” was added to the dictionary: English")]
    [InlineData(WordAdditionOutcome.AlreadyAdded, "“kubectl” is already in the dictionary: English")]
    public void AWord_IsNamedWithItsLanguage(WordAdditionOutcome outcome, string expected)
    {
        using AdditionViewModel viewModel = Create(new WordAddition(outcome, "kubectl", ["en"]));

        Assert.Equal(expected, viewModel.Text);
        Assert.False(viewModel.IsQuestion);
        Assert.Empty(viewModel.Choices);
    }

    [Fact]
    public void EveryOutcome_HasATextOfItsOwn()
    {
        string[] texts = [.. Enum.GetValues<WordAdditionOutcome>().Select(outcome =>
        {
            using AdditionViewModel viewModel = Create(new WordAddition(outcome, "word", ["en"]));
            return viewModel.Text;
        })];

        Assert.Equal(texts.Length, texts.Distinct().Count());
    }

    [Fact]
    public void TheQuestion_OffersEachLanguageByItsOwnName_AndAnAnswerClosesTheWindow()
    {
        using AdditionViewModel viewModel = Create(_question);
        int closed = 0;
        viewModel.CloseRequested += (_, _) => closed++;

        Assert.Equal("Which language is “кава”?", viewModel.Text);
        Assert.Equal(["Русский", "Українська"], viewModel.Choices.Select(choice => choice.Text));
        viewModel.Choices[1].Command.Execute(null);

        Assert.Equal(["uk"], _answers);
        Assert.Equal(1, closed);
    }

    [Fact]
    public void AQuestionAboutAWordAddedBefore_NamesTheLanguagesThatHaveIt_AndOffersTheOthers()
    {
        using AdditionViewModel viewModel = Create(new WordAddition(WordAdditionOutcome.LanguageNeeded, "кава", ["ru"]) { AddedBefore = ["uk"] });

        Assert.Equal("“кава” is already in the dictionary: Українська. Add it to another language?", viewModel.Text);
        Assert.Equal(["Русский"], viewModel.Choices.Select(choice => choice.Text));
    }

    [Fact]
    public void Cancel_ClosesTheWindow_AndAnswersNothing()
    {
        using AdditionViewModel viewModel = Create(_question);
        int closed = 0;
        viewModel.CloseRequested += (_, _) => closed++;

        viewModel.CancelCommand.Execute(null);

        Assert.Empty(_answers);
        Assert.Equal(1, closed);
    }

    [Theory]
    [InlineData(WordAdditionOutcome.Added, 4)]
    [InlineData(WordAdditionOutcome.LanguageNeeded, 15)]
    public void TheWindow_ClosesByItself_AndAnswersNothing(WordAdditionOutcome outcome, int seconds)
    {
        using AdditionViewModel viewModel = Create(_question with { Outcome = outcome });
        int closed = 0;
        viewModel.CloseRequested += (_, _) => closed++;

        _time.Advance(TimeSpan.FromSeconds(seconds) - TimeSpan.FromMilliseconds(1));
        RunPosted();
        Assert.Equal(0, closed);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        RunPosted();

        Assert.Equal(1, closed);
        Assert.Empty(_answers);
    }

    [Fact]
    public async Task TheWindow_ShowsTheQuestion_TakesNoFocus_AndAClickOnALanguageAnswers()
    {
        (string? text, string?[] buttons, bool activated, bool inTaskbar, bool closed) = await ui.OnUiThread(() =>
        {
            var window = new AdditionWindow(Create(_question));
            bool closed = false;
            window.Closed += (_, _) => closed = true;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Button[] shown = Buttons(window);
            string? text = window.GetVisualDescendants().OfType<TextBlock>().First(block => block.Name == "Message").Text;
            string?[] captions = [.. shown.Select(button => button.Content as string)];
            Point middle = shown[0].TranslatePoint(new Point(shown[0].Bounds.Width / 2, shown[0].Bounds.Height / 2), window)!.Value;
            window.MouseDown(middle, MouseButton.Left);
            window.MouseUp(middle, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            return (text, captions, window.ShowActivated, window.ShowInTaskbar, closed);
        });

        Assert.Equal("Which language is “кава”?", text);
        Assert.Equal(["Русский", "Українська", "Cancel"], buttons);
        Assert.False(activated);
        Assert.False(inTaskbar);
        Assert.True(closed);
        Assert.Equal(["ru"], _answers);
    }

    [Fact]
    public async Task ALaterAddition_TakesTheWindowsPlace_AndAResultHasNoButtons()
    {
        (int buttons, bool firstClosed) = await ui.OnUiThread(() =>
        {
            var first = new AdditionWindow(Create(_question));
            bool firstClosed = false;
            first.Closed += (_, _) => firstClosed = true;
            first.Show();
            var second = new AdditionWindow(Create(new WordAddition(WordAdditionOutcome.Added, "кава", ["ru"])));
            AdditionWindow.ShowLatest([first], () => second);
            Dispatcher.UIThread.RunJobs();
            int buttons = Buttons(second).Length;
            second.Close();
            return (buttons, firstClosed);
        });

        Assert.True(firstClosed);
        Assert.Equal(0, buttons);
    }

    private static Button[] Buttons(AdditionWindow window) =>
        [.. window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible)];

    private AdditionViewModel Create(WordAddition addition) =>
        new(addition, UiTexts.For(UiLanguage.English, CultureInfo.InvariantCulture), _answers.Add, _posted.Enqueue, _time);

    private void RunPosted()
    {
        while (_posted.TryDequeue(out Action? action))
        {
            action();
        }
    }
}
