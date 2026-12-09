using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.UserData;

/// <summary>An exception (ADR-0013), as the UI lists it (ticket 060): never convert its key sequence from one language to another.</summary>
public sealed class UserException
{
    internal UserException(string form, string fromLanguage, string toLanguage, ExceptionSource source, DateTimeOffset createdAt)
    {
        Form = form;
        FromLanguage = fromLanguage;
        ToLanguage = toLanguage;
        Source = source;
        CreatedAt = createdAt;
        var keys = new ExceptionKey[form.Length / KeySequenceForms.CharsPerKey];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = new ExceptionKey(ScanCode.FromValue(form[i * KeySequenceForms.CharsPerKey]), (ModifierState)form[(i * KeySequenceForms.CharsPerKey) + 1]);
        }

        Keys = keys;
    }

    /// <summary>The key sequence, Shift and Caps Lock left out, for the UI to render in a layout.</summary>
    public IReadOnlyList<ExceptionKey> Keys { get; }

    /// <summary>The source language of the conversion direction.</summary>
    public string FromLanguage { get; }

    /// <summary>The target language of the conversion direction.</summary>
    public string ToLanguage { get; }

    /// <summary>Whether the user created it or an undo did.</summary>
    public ExceptionSource Source { get; }

    /// <summary>When it was created.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>The key-sequence form of its keys.</summary>
    internal string Form { get; }

    /// <summary>Whether a key sequence is this exception's, Shift and Caps Lock ignored.</summary>
    /// <param name="keySequence">A key sequence.</param>
    /// <returns><see langword="true"/> if its key-sequence form is this exception's.</returns>
    public bool Matches(ReadOnlySpan<Keystroke> keySequence) => KeySequenceForms.Of(keySequence) == Form;

    /// <summary>A content-free description: the number of keys, never the keys (ADR-0011).</summary>
    /// <returns>The description.</returns>
    public override string ToString() =>
        $"UserException {{ Keys = ({Keys.Count} keys), FromLanguage = {FromLanguage}, ToLanguage = {ToLanguage}, Source = {Source} }}";
}
