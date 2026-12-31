using System.Reflection;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The context histories (CONTEXT: context history; ARCHITECTURE §6, ADR-0007, ADR-0026, ticket 025): for each focus
/// context, the language labels of its last 8 tokens, each with the time it was recorded, never a word. A history expires
/// once 10 minutes have passed since its newest label: the user has not written in that context for that long. On a
/// clock the tests move.
/// </summary>
public sealed class ContextHistoriesTests
{
    private static readonly FocusContextId _a = FocusSnapshots.TextField.Id;
    private static readonly FocusContextId _b = FocusSnapshots.OtherTextField.Id;

    [Fact]
    public void AHistory_HoldsTheLabelsRecordedInItsFocusContext_OldestFirst()
    {
        var histories = new ContextHistories(new ManualTime());

        histories.Record(_a, "uk");
        histories.Record(_a, "ru");
        histories.Record(_a, "uk");

        Assert.Equal(["uk", "ru", "uk"], histories.LanguagesOf(_a));
    }

    [Fact]
    public void AHistory_KeepsItsLast8Labels()
    {
        var histories = new ContextHistories(new ManualTime());
        histories.Record(_a, "ru");
        for (int i = 0; i < 7; i++)
        {
            histories.Record(_a, "uk");
        }

        Assert.Equal(["ru", "uk", "uk", "uk", "uk", "uk", "uk", "uk"], histories.LanguagesOf(_a));

        histories.Record(_a, "en");

        Assert.Equal(["uk", "uk", "uk", "uk", "uk", "uk", "uk", "en"], histories.LanguagesOf(_a));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "en")]
    [InlineData(2, "uk en")]
    [InlineData(5, "ru uk en")]
    public void TheEndOfAMessage_DropsItsLabels_ButThoseOfTheMessageAfterIt(int keep, string left)
    {
        var histories = new ContextHistories(new ManualTime());
        histories.Record(_a, "ru");
        histories.Record(_a, "uk");
        histories.Record(_a, "en");
        histories.Record(_b, "ru");

        histories.End(_a, keep);

        Assert.Equal(left.Split(' ', StringSplitOptions.RemoveEmptyEntries), histories.LanguagesOf(_a));
        Assert.Equal(["ru"], histories.LanguagesOf(_b));
        Assert.Equal(left.Length == 0 ? 1 : 2, histories.Count);
    }

    [Fact]
    public void TheEndOfAMessageWithoutLabels_ChangesNothing()
    {
        var histories = new ContextHistories(new ManualTime());

        histories.End(_a);

        Assert.Equal(0, histories.Count);
    }

    [Fact]
    public void EachFocusContext_HasAHistoryOfItsOwn()
    {
        var histories = new ContextHistories(new ManualTime());

        histories.Record(_a, "uk");
        histories.Record(_b, "ru");

        Assert.Equal(["uk"], histories.LanguagesOf(_a));
        Assert.Equal(["ru"], histories.LanguagesOf(_b));
        Assert.Empty(histories.LanguagesOf(new FocusContextId("third editor")));
    }

    [Fact]
    public void AHistory_Expires10MinutesAfterItsNewestLabel()
    {
        var time = new ManualTime();
        var histories = new ContextHistories(time);
        histories.Record(_a, "uk");

        time.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromTicks(1));
        Assert.Equal(["uk"], histories.LanguagesOf(_a));

        time.Advance(TimeSpan.FromTicks(1));
        Assert.Empty(histories.LanguagesOf(_a));
    }

    [Fact]
    public void ANewLabel_KeepsTheWholeHistoryAlive()
    {
        // 10 minutes of inactivity: the older labels last as long as the newest.
        var time = new ManualTime();
        var histories = new ContextHistories(time);
        histories.Record(_a, "uk");
        time.Advance(TimeSpan.FromMinutes(9));
        histories.Record(_a, "ru");
        time.Advance(TimeSpan.FromMinutes(9));

        Assert.Equal(["uk", "ru"], histories.LanguagesOf(_a));

        time.Advance(TimeSpan.FromMinutes(1));

        Assert.Empty(histories.LanguagesOf(_a));
    }

    [Fact]
    public void AnExpiredHistory_StartsAfreshWithItsNextLabel()
    {
        var time = new ManualTime();
        var histories = new ContextHistories(time);
        histories.Record(_a, "uk");
        time.Advance(TimeSpan.FromMinutes(10));

        histories.Record(_a, "ru");

        Assert.Equal(["ru"], histories.LanguagesOf(_a));
    }

    [Fact]
    public void ExpiredHistories_AreDropped_WhenALabelIsRecorded()
    {
        // Kept for the focus contexts the user wrote in for the last 10 minutes only, however many they visit.
        var time = new ManualTime();
        var histories = new ContextHistories(time);
        histories.Record(_a, "uk");
        time.Advance(TimeSpan.FromMinutes(5));
        histories.Record(_b, "ru");
        time.Advance(TimeSpan.FromMinutes(5));

        histories.Record(new FocusContextId("third editor"), "en");

        Assert.Equal(2, histories.Count);
        Assert.Equal(["ru"], histories.LanguagesOf(_b));
    }

    [Fact]
    public void ReplacingTheNewestLabel_KeepsTheOthers()
    {
        // Ticket 028: a manual conversion's language takes the place of the token's own label.
        var histories = new ContextHistories(new ManualTime());
        histories.Record(_a, "uk");
        histories.Record(_a, "ru");
        histories.Record(_b, "ru");

        histories.ReplaceNewest(_a, "en");

        Assert.Equal(["uk", "en"], histories.LanguagesOf(_a));
        Assert.Equal(["ru"], histories.LanguagesOf(_b));
    }

    [Fact]
    public void AnUndo_RemovesTheNewestLabel_KeepingTheOthers()
    {
        // ADR-0043: as if the correction undone had not happened.
        var histories = new ContextHistories(new ManualTime());
        histories.Record(_a, "uk");
        histories.Record(_a, "ru");
        histories.Record(_b, "ru");

        histories.RemoveNewest(_a);
        histories.RemoveNewest(_b);
        histories.RemoveNewest(new FocusContextId("third editor"));

        Assert.Equal(["uk"], histories.LanguagesOf(_a));
        Assert.Empty(histories.LanguagesOf(_b));
        Assert.Equal(1, histories.Count);
    }

    [Fact]
    public void ALabelRemoved_LeavesTheNewerAndTheOlderOnes()
    {
        // Ticket 092: an undo from the journal's window may come after other labels.
        var time = new ManualTime();
        var histories = new ContextHistories(time);
        histories.Record(_a, "uk");
        time.Advance(TimeSpan.FromSeconds(1));
        LanguageLabel label = histories.Record(_a, "ru");
        time.Advance(TimeSpan.FromSeconds(1));
        histories.Record(_a, "en");
        LanguageLabel only = histories.Record(_b, "ru");

        histories.Remove(_a, label);
        histories.Remove(_a, label);
        histories.Remove(_b, only);
        histories.Remove(new FocusContextId("third editor"), only);

        Assert.Equal(["uk", "en"], histories.LanguagesOf(_a));
        Assert.Empty(histories.LanguagesOf(_b));
        Assert.Equal(1, histories.Count);
    }

    [Fact]
    public void LabelsPutBack_StandWhereTheLabelRemovedStood()
    {
        // ADR-0080: an undo gives the words a correction took their labels back; the user's switch since changes only what the label tells.
        var histories = new ContextHistories(new ManualTime());
        histories.Record(_a, "en");
        histories.Record(_a, "uk");
        histories.Record(_a, "be");
        LanguageLabel[] taken = [histories.RemoveNewest(_a)!.Value, histories.RemoveNewest(_a)!.Value];
        LanguageLabel label = histories.Record(_a, "ru", ofTellingWord: true);
        histories.Record(_a, "en");
        histories.ForgetTellingWords();

        histories.Remove(_a, label, taken);

        Assert.Equal(["en", "uk", "be", "en"], histories.LanguagesOf(_a));
        Assert.Null(histories.RemoveNewest(_b));
    }

    [Fact]
    public void LabelsPutBack_MakeAHistoryOfTheOnlyLabel_AndNeverMoreThanItKeeps()
    {
        var histories = new ContextHistories(new ManualTime());
        LanguageLabel only = histories.Record(_a, "ru");
        histories.Remove(_a, only, [new LanguageLabel("uk", 0)]);
        for (int i = 1; i < ContextHistories.Capacity; i++)
        {
            histories.Record(_b, "ru");
        }

        histories.Remove(_b, histories.Record(_b, "en"), [new LanguageLabel("uk", 0), new LanguageLabel("uk", 0)]);

        Assert.Equal(["uk"], histories.LanguagesOf(_a));
        Assert.Equal(["ru", "ru", "ru", "ru", "ru", "ru", "uk", "uk"], histories.LanguagesOf(_b));
    }

    [Fact]
    public void ReplacingTheNewestLabelOfAContextWithoutAHistory_RecordsTheLabel()
    {
        var time = new ManualTime();
        var histories = new ContextHistories(time);
        histories.Record(_b, "uk");
        time.Advance(ContextHistories.IdleTimeout);

        histories.ReplaceNewest(_a, "en");
        histories.ReplaceNewest(_b, "en");

        Assert.Equal(["en"], histories.LanguagesOf(_a));
        Assert.Equal(["en"], histories.LanguagesOf(_b));
    }

    [Fact]
    public void ATellingWord_CountsUntilTheUserSwitches_AndItsLabelStays()
    {
        var histories = new ContextHistories(new ManualTime());
        histories.Record(_a, "ru", ofTellingWord: true);
        histories.Record(_a, "uk");
        histories.Record(_b, "ru");

        Assert.Equal((true, false), (histories.HasTellingWord(_a), histories.HasTellingWord(_b)));

        histories.ForgetTellingWords();

        Assert.False(histories.HasTellingWord(_a));
        Assert.Equal(["ru", "uk"], histories.LanguagesOf(_a));
    }

    [Fact]
    public void ATellingWordOfAnExpiredHistory_TellsNothing()
    {
        var time = new ManualTime();
        var histories = new ContextHistories(time);
        histories.Record(_a, "ru", ofTellingWord: true);

        time.Advance(ContextHistories.IdleTimeout);

        Assert.False(histories.HasTellingWord(_a));
    }

    [Fact]
    public void TheContextHistories_HoldLanguageLabelsAndTimestampsOnly()
    {
        // ADR-0007: never a word. The histories hold their clock and, keyed by focus context, queues of labels; a label is
        // a language, a timestamp and whether a telling word gave it (ADR-0079), the language its only string.
        Assert.Equal([typeof(Dictionary<FocusContextId, Queue<LanguageLabel>>), typeof(TimeProvider)], FieldTypesOf(typeof(ContextHistories)));
        Assert.Equal([typeof(bool), typeof(long), typeof(string)], FieldTypesOf(typeof(LanguageLabel)));
        Assert.Equal(typeof(string), typeof(LanguageLabel).GetProperty(nameof(LanguageLabel.Language))!.PropertyType);
        Assert.Equal(typeof(long), typeof(LanguageLabel).GetProperty(nameof(LanguageLabel.Timestamp))!.PropertyType);
    }

    /// <summary>The types of a type's instance fields, of any accessibility, ordered by name.</summary>
    private static Type[] FieldTypesOf(Type type) =>
        [.. type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Select(field => field.FieldType).OrderBy(fieldType => fieldType.Name, StringComparer.Ordinal)];
}
