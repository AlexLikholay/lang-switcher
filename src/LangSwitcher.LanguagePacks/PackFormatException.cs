namespace LangSwitcher.LanguagePacks;

/// <summary>A pack was rejected; <see cref="Reason"/> says why.</summary>
public sealed class PackFormatException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="reason">Why the pack was rejected.</param>
    public PackFormatException(PackRejection reason)
        : base($"The language pack was rejected: {reason}.") => Reason = reason;

    /// <summary>Creates the exception for a failure to read the file.</summary>
    /// <param name="reason">Why the pack was rejected.</param>
    /// <param name="innerException">The failure.</param>
    public PackFormatException(PackRejection reason, Exception innerException)
        : base($"The language pack was rejected: {reason}.", innerException) => Reason = reason;

    /// <summary>Why the pack was rejected.</summary>
    public PackRejection Reason { get; }
}
