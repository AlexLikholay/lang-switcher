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
    internal sealed record NoAction : Decision;

    /// <summary>Replace the as-typed text with the plan's text, then switch to the plan's layout.</summary>
    /// <param name="Plan">What the injector does; holds typed content, never logged.</param>
    internal sealed record Convert(ReplacementPlan Plan) : Decision;
}
