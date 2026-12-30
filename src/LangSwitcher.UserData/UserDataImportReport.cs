namespace LangSwitcher.UserData;

/// <summary>
/// What an import of a user-data file did (ticket 062, <c>docs/user-data-format.md</c>): content-free, so the UI can show
/// it and nothing typed reaches a log (ADR-0011).
/// </summary>
/// <param name="Failure">Why the file as a whole could not be imported, in which case nothing was applied; or null.</param>
/// <param name="Added">The records added to the store.</param>
/// <param name="AlreadyPresent">The valid records the store had already (or that an earlier line of the file added): unchanged.</param>
/// <param name="Errors">The malformed lines, in order: not imported.</param>
public sealed record UserDataImportReport(UserDataImportFailure? Failure, int Added, int AlreadyPresent, IReadOnlyList<UserDataImportError> Errors);

/// <summary>A malformed line of a user-data file: its number (from 1, every line counted) and what is wrong with it.</summary>
/// <param name="LineNumber">The line's number, from 1.</param>
/// <param name="Error">What is wrong with it.</param>
public readonly record struct UserDataImportError(int LineNumber, UserDataLineError Error);

/// <summary>Why a user-data file as a whole could not be imported; nothing was applied.</summary>
public enum UserDataImportFailure
{
    /// <summary>The file could not be read.</summary>
    Unreadable,

    /// <summary>The file is not UTF-8 text.</summary>
    NotUtf8,

    /// <summary>The file is larger than <see cref="UserDataTransfer.MaxImportBytes"/>.</summary>
    TooLarge,
}

/// <summary>What is wrong with a malformed line of a user-data file.</summary>
public enum UserDataLineError
{
    /// <summary>The first field is no record kind this version knows.</summary>
    UnknownKind,

    /// <summary>The line has too few fields, or a field after the record's that is no <c>#</c> comment.</summary>
    WrongFieldCount,

    /// <summary>A language is no BCP-47 primary subtag in lower case, or an exception's two languages are one.</summary>
    InvalidLanguage,

    /// <summary>The word is empty, or has white space or a control character.</summary>
    InvalidWord,

    /// <summary>The word has a character no word of its language has.</summary>
    OtherLetters,

    /// <summary>The key sequence is empty or has a key that is not as documented.</summary>
    InvalidKeys,

    /// <summary>The source is none the record kind has.</summary>
    InvalidSource,
}
