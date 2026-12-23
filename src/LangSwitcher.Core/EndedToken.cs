using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// A copy of a token a word boundary ended, which outlives the token buffer's memory (ticket 113): the tokens before the previous
/// one, for the short-word run (ADR-0057). Holds typed content: in memory only.
/// </summary>
/// <param name="token">The token copied.</param>
internal sealed class EndedToken(Token token)
{
    private readonly Keystroke[] _keys = token.Keys.ToArray();
    private readonly BoundaryKind _boundary = token.Boundary;
    private readonly bool _isIncomplete = token.IsIncomplete;
    private readonly bool _isManual = token.IsManual;
    private readonly bool _isLabelled = token.IsLabelled;
    private readonly bool _followsDeletion = token.FollowsDeletion;
    private readonly bool _isUnproved = token.IsUnproved;
    private readonly bool _isConverted = token.IsConverted;
    private readonly bool _isUndone = token.IsUndone;
    private readonly SentenceStart _sentenceStart = token.SentenceStart;

    /// <summary>The token, a view of this copy.</summary>
    internal Token Token =>
        new(_keys, _boundary, _isIncomplete, _isManual, _isLabelled, _followsDeletion, _isUnproved, _isConverted, _isUndone, _sentenceStart);
}
