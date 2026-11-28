using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Reads the events of a keyboard source in a test, the source's one consumer. Every read is bounded by a timeout, so a
/// missing event fails the test instead of hanging it.
/// </summary>
internal sealed class InputEventReader : IAsyncDisposable
{
    private readonly CancellationTokenSource _timeout;
    private readonly IAsyncEnumerator<InputEvent> _events;

    internal InputEventReader(IKeyboardSource source)
    {
        _timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        _events = source.Events.GetAsyncEnumerator(_timeout.Token);
    }

    /// <summary>Reads exactly <paramref name="count"/> events.</summary>
    internal Task<List<InputEvent>> ReadAsync(int count, TimeSpan timeout) =>
        ReadAsync(read => read.Count == count, timeout);

    /// <summary>Reads events up to and including the first one <paramref name="isLast"/> accepts.</summary>
    internal Task<List<InputEvent>> ReadUntilAsync(Func<InputEvent, bool> isLast, TimeSpan timeout) =>
        ReadAsync(read => isLast(read[^1]), timeout);

    /// <summary>Whether the events end (the source was disposed) within <paramref name="timeout"/> without another event.</summary>
    internal async Task<bool> EndsAsync(TimeSpan timeout)
    {
        _timeout.CancelAfter(timeout);
        return !await _events.MoveNextAsync();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _events.DisposeAsync();
        }
        finally
        {
            _timeout.Dispose();
        }
    }

    private async Task<List<InputEvent>> ReadAsync(Func<List<InputEvent>, bool> done, TimeSpan timeout)
    {
        var read = new List<InputEvent>();
        _timeout.CancelAfter(timeout);
        try
        {
            while (await _events.MoveNextAsync())
            {
                read.Add(_events.Current);
                if (done(read))
                {
                    _timeout.CancelAfter(Timeout.InfiniteTimeSpan);
                    return read;
                }
            }
        }
        catch (OperationCanceledException) when (!TestContext.Current.CancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Only {read.Count} events arrived within {timeout}: {string.Join(", ", read)}.");
        }

        throw new InvalidOperationException($"The events ended after {read.Count}: {string.Join(", ", read)}.");
    }
}
