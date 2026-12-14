using LangSwitcher.Core;
using LangSwitcher.UserData.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// The typo exceptions of the store's contract (IUserStore, ticket 081) before ticket 086 persists them: matched in the
/// lower-cased lookup form and only in their language, held in memory only, so nothing typed reaches the disk (ADR-0027),
/// and gone after "delete all my data".
/// </summary>
public sealed class TypoExceptionsInMemoryTests : IDisposable
{
    private readonly TempDirectory _directory = new();
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero));

    public void Dispose() => _directory.Dispose();

    private SqliteUserStore Open() => SqliteUserStore.Open(_directory.Path, _diagnostics, _time);

    [Fact]
    public void AnAddedTypoException_IsFoundAtOnce_InAnyCase_AndOnlyInItsLanguage()
    {
        using SqliteUserStore store = Open();

        store.AddTypoException("ru", "Пирвет", TypoExceptionSource.Undo);

        Assert.True(store.HasTypoException("ru", "пирвет"));
        Assert.True(store.HasTypoException("ru", "ПИРВЕТ"));
        Assert.False(store.HasTypoException("uk", "пирвет"));
        Assert.False(store.HasTypoException("ru", "пирве"));
    }

    [Fact]
    public void ATypoException_IsNoWordOfTheUserLexicon_AndIsNotPersisted()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddTypoException("ru", "пирвет", TypoExceptionSource.Manual);

            Assert.False(store.ContainsWord("ru", "пирвет"));
            Assert.Empty(store.Words());
        }

        using SqliteUserStore reopened = Open();
        Assert.False(reopened.HasTypoException("ru", "пирвет"));
    }

    [Fact]
    public void DeleteAll_RemovesTheTypoExceptions()
    {
        using SqliteUserStore store = Open();
        store.AddTypoException("ru", "пирвет", TypoExceptionSource.Ignored);

        _ = store.DeleteAll();

        Assert.False(store.HasTypoException("ru", "пирвет"));
    }
}
