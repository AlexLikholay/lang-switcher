using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// The text surface (CONTEXT): the fake platform's stand-in for the target application's text input, with text, caret
/// and selection. It types the keys it receives under the layout they are rendered in, and applies replacement plans as
/// the injector's keys would.
/// </summary>
/// <remarks>
/// What a key does: a printable key types its layout-map entry (nothing without one, or for a dead key: the surface
/// does not compose dead keys, and no committed snapshot has one); Space, Enter and Tab type a space, a line feed and a
/// tab; Backspace and Delete delete the selection, or the UTF-16 unit before or after the caret (Backspace: a line break of
/// a carriage return and a line feed as one). Typed text replaces the
/// selection. Key-ups, modifier keys, shortcuts (Ctrl, Alt or Win held) and every other key type nothing and leave the
/// caret where it is: navigation keys are not modelled. Not thread-safe: the fake platform runs on one thread at a time
/// (ticket 020).
/// </remarks>
public sealed class FakeTextSurface
{
    private string _text;
    private int _selectionStart;
    private int _selectionLength;

    /// <summary>Creates a surface holding a text, with the caret at its end and nothing selected.</summary>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public FakeTextSurface(string text = "")
    {
        ArgumentNullException.ThrowIfNull(text);
        _text = text;
        _selectionStart = text.Length;
    }

    /// <summary>The text.</summary>
    public string Text => _text;

    /// <summary>The caret: where typed text goes, at the end of the selection.</summary>
    public int Caret => _selectionStart + _selectionLength;

    /// <summary>Where the selection starts.</summary>
    public int SelectionStart => _selectionStart;

    /// <summary>How many UTF-16 units are selected; 0 when nothing is.</summary>
    public int SelectionLength => _selectionLength;

    /// <summary>The selected text; empty when nothing is selected.</summary>
    public string SelectedText => _text.Substring(_selectionStart, _selectionLength);

    /// <summary>The text before the caret, which verification reads.</summary>
    public string TextBeforeCaret => _text[..Caret];

    /// <summary>
    /// The application's own correction (e.g. Word's AutoCorrect), or <see langword="null"/>: after every key the surface
    /// receives (a plan's text counts as one), it gets the text before the caret and returns the text that replaces it.
    /// </summary>
    public Func<string, string>? AutoCorrect { get; set; }

    /// <summary>Selects a range; the caret moves to its end.</summary>
    /// <param name="start">Where the selection starts.</param>
    /// <param name="length">How many UTF-16 units; 0 just moves the caret.</param>
    /// <exception cref="ArgumentOutOfRangeException">The range is not inside the text.</exception>
    public void Select(int start, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, _text.Length);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, _text.Length - start);
        (_selectionStart, _selectionLength) = (start, length);
    }

    /// <summary>Receives a key, as the platform delivers or replays it.</summary>
    /// <param name="key">The key.</param>
    /// <param name="layout">The map of the layout active when the key arrives; <see langword="null"/> when none is installed.</param>
    public void Type(Keystroke key, LayoutMap? layout)
    {
        if (key.Direction == KeyDirection.Up || key.IsShortcut())
        {
            return;
        }

        switch (key.Kind)
        {
            case KeyKind.Printable:
                if (layout?.Lookup(key.Code, key.Modifiers) is { IsDeadKey: false } entry)
                {
                    Insert(entry.Text);
                }

                break;
            case KeyKind.Space or KeyKind.Enter or KeyKind.Tab:
                Insert(WhiteSpaceOf(key.Kind.ToBoundaryKind()));
                break;
            case KeyKind.Backspace:
                Backspace();
                break;
            case KeyKind.Delete:
                Delete();
                break;
            default:
                break;
        }
    }

    /// <summary>Applies a replacement plan: its backspaces, its text, then its boundary key.</summary>
    /// <param name="plan">The plan.</param>
    /// <exception cref="ArgumentNullException"><paramref name="plan"/> is null.</exception>
    public void Apply(ReplacementPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        for (int i = 0; i < plan.Backspaces; i++)
        {
            Backspace();
        }

        if (plan.Text.Length > 0)
        {
            Insert(plan.Text);
        }

        if (plan.Boundary != BoundaryKind.None)
        {
            Insert(WhiteSpaceOf(plan.Boundary));
        }
    }

    private static string WhiteSpaceOf(BoundaryKind boundary) => boundary switch
    {
        BoundaryKind.Space => " ",
        BoundaryKind.Enter => "\n",
        _ => "\t",
    };

    /// <summary>Types text in place of the selection.</summary>
    private void Insert(string text)
    {
        _text = _text.Remove(_selectionStart, _selectionLength).Insert(_selectionStart, text);
        (_selectionStart, _selectionLength) = (_selectionStart + text.Length, 0);
        Corrected();
    }

    private void Backspace()
    {
        if (_selectionLength > 0)
        {
            DeleteSelection();
        }
        else if (_selectionStart > 0)
        {
            // A line break of a carriage return and a line feed goes with one press, as in a Windows edit control (ticket 029).
            int length = _selectionStart > 1 && _text[_selectionStart - 2] == '\r' && _text[_selectionStart - 1] == '\n' ? 2 : 1;
            _text = _text.Remove(_selectionStart - length, length);
            _selectionStart -= length;
        }

        Corrected();
    }

    private void Delete()
    {
        if (_selectionLength > 0)
        {
            DeleteSelection();
        }
        else if (_selectionStart < _text.Length)
        {
            _text = _text.Remove(_selectionStart, 1);
        }

        Corrected();
    }

    private void DeleteSelection()
    {
        _text = _text.Remove(_selectionStart, _selectionLength);
        _selectionLength = 0;
    }

    /// <summary>The application's own correction after a key, if it has one.</summary>
    private void Corrected()
    {
        if (AutoCorrect is not { } autoCorrect)
        {
            return;
        }

        string before = TextBeforeCaret;
        string corrected = autoCorrect(before);
        if (corrected != before)
        {
            _text = corrected + _text[Caret..];
            (_selectionStart, _selectionLength) = (corrected.Length, 0);
        }
    }
}
