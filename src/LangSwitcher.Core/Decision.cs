using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The output of the decision policy for a token (CONTEXT: decision): <see cref="NoAction"/> or <see cref="Convert"/>.
/// The family is closed: only the types nested here derive from it.
/// </summary>
internal abstract record Decision
{
    private Decision()
    {
    }

    /// <summary>Leave the text as it is; the closing key is replayed.</summary>
    /// <param name="Reason">Why: content-free, never typed content.</param>
    internal sealed record NoAction(NoActionReason Reason) : Decision;

    /// <summary>Replace the as-typed text with the plan's text, then switch to the plan's layout.</summary>
    /// <param name="TargetLanguage">
    /// The language converted to, which the context history records; <see langword="null"/> when the text's layouts left
    /// are of several languages, which the same-script tie-break did not tell apart.
    /// </param>
    /// <param name="Plan">What the injector does; holds typed content, never logged.</param>
    internal sealed record Convert(string? TargetLanguage, ReplacementPlan Plan) : Decision;
}
