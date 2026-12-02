namespace LangSwitcher.Core;

/// <summary>
/// Why the token filter blocked a candidate (ARCHITECTURE §5.4 step 3, ADR-0005, ADR-0022, ticket 022): one
/// content-free code per rule. Declared in the order the rules are checked: when several rules would block a candidate,
/// the first one is its reason.
/// </summary>
internal enum TokenFilterReason
{
    /// <summary>Shape rule: the as-typed core is camelCase or PascalCase.</summary>
    CamelCase,

    /// <summary>Shape rule: the as-typed core is in ALL CAPS and 2 to 4 characters long.</summary>
    AllCaps,

    /// <summary>Shape rule: the letters of the as-typed core are of more than one script.</summary>
    MixedScripts,

    /// <summary>Character rule: a digit.</summary>
    Digit,

    /// <summary>Character rule: <c>@</c>.</summary>
    At,

    /// <summary>Character rule: <c>://</c>.</summary>
    Url,

    /// <summary>Character rule: <c>\</c>.</summary>
    Backslash,

    /// <summary>Character rule: <c>/</c>.</summary>
    Slash,

    /// <summary>Character rule: <c>_</c>.</summary>
    Underscore,

    /// <summary>Character rule: a <c>.</c> inside the core.</summary>
    InnerDot,
}
