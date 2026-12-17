using System.Globalization;

namespace LangSwitcher.App.Diagnostics;

/// <summary>
/// An exception as the crash log keeps it (ADR-0029): each exception's type, HRESULT and stack trace, its inner
/// exceptions alike, and never its message, data or <c>ToString</c>, which may quote typed text.
/// </summary>
internal static class CrashReport
{
    /// <summary>How deep inner exceptions are followed.</summary>
    private const int MaxDepth = 8;

    /// <summary>The lines of an exception and its inner exceptions, content-free.</summary>
    internal static IEnumerable<string> Lines(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return Lines(exception, depth: 0, prefix: "exception");
    }

    private static IEnumerable<string> Lines(Exception exception, int depth, string prefix)
    {
        yield return string.Create(CultureInfo.InvariantCulture, $"{prefix} {exception.GetType().FullName} hresult=0x{exception.HResult:X8}");
        foreach (string frame in (exception.StackTrace ?? string.Empty).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            yield return "  " + frame;
        }

        if (depth >= MaxDepth)
        {
            yield break;
        }

        IEnumerable<Exception> inner = exception is AggregateException aggregate
            ? aggregate.InnerExceptions
            : exception.InnerException is { } one ? [one] : [];
        foreach (Exception next in inner)
        {
            foreach (string line in Lines(next, depth + 1, "inner"))
            {
                yield return "  " + line;
            }
        }
    }
}
