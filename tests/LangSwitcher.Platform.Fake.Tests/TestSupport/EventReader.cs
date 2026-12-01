using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake.Tests.TestSupport;

/// <summary>
/// Reads a keyboard source's events one at a time, as the engine does, and keeps them: the script plays as far as the
/// events read, so a test can act (open the gate, inject) between two of them.
/// </summary>
/// <param name="source">The keyboard source.</param>
internal sealed class EventReader(FakeKeyboardSource source) : IAsyncDisposable
{
    private readonly IAsyncEnumerator<InputEvent> _events = source.Events.GetAsyncEnumerator(TestContext.Current.CancellationToken);

    /// <summary>Every event read so far, in order.</summary>
    internal List<InputEvent> Read { get; } = [];

    /// <summary>The keystrokes of the events read so far (passed, held or closing), in order.</summary>
    internal Keystroke[] Keystrokes =>
    [
        .. Read.Select(inputEvent => inputEvent switch
        {
            KeystrokeEvent keystroke => (Keystroke?)keystroke.Keystroke,
            BoundaryHeld boundary => boundary.Keystroke,
            UndoRequested undo => undo.Keystroke,
            _ => null,
        })
        .OfType<Keystroke>(),
    ];

    /// <summary>Plays a whole script: reads every event of a source to the end.</summary>
    /// <param name="source">The keyboard source.</param>
    /// <returns>The events.</returns>
    internal static async Task<List<InputEvent>> PlayAsync(FakeKeyboardSource source)
    {
        await using var reader = new EventReader(source);
        return await reader.ToEndAsync();
    }

    /// <summary>Reads events up to and including the next one of a type.</summary>
    /// <typeparam name="TEvent">The type.</typeparam>
    /// <returns>That event.</returns>
    internal async Task<TEvent> NextAsync<TEvent>()
        where TEvent : InputEvent
    {
        while (await _events.MoveNextAsync())
        {
            Read.Add(_events.Current);
            if (_events.Current is TEvent found)
            {
                return found;
            }
        }

        throw Xunit.Sdk.FailException.ForFailure($"The events ended before a {typeof(TEvent).Name}.");
    }

    /// <summary>Reads the next events.</summary>
    /// <param name="count">How many.</param>
    /// <returns>Those events.</returns>
    internal async Task<InputEvent[]> NextAsync(int count)
    {
        var next = new InputEvent[count];
        for (int i = 0; i < count; i++)
        {
            Assert.True(await _events.MoveNextAsync(), $"The events ended after {i} of {count}.");
            next[i] = _events.Current;
            Read.Add(next[i]);
        }

        return next;
    }

    /// <summary>Reads the events to the end.</summary>
    /// <returns>Every event read, from the first.</returns>
    internal async Task<List<InputEvent>> ToEndAsync()
    {
        while (await _events.MoveNextAsync())
        {
            Read.Add(_events.Current);
        }

        return Read;
    }

    public ValueTask DisposeAsync() => _events.DisposeAsync();
}
