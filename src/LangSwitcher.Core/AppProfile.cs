namespace LangSwitcher.Core;

/// <summary>The mode of an app profile (CONTEXT, ARCHITECTURE §6, ADR-0024): which pair of threshold sets decides.</summary>
internal enum ProfileMode
{
    /// <summary><c>normal</c>: the normal threshold sets.</summary>
    Normal,

    /// <summary><c>strict</c>: the strict threshold sets, which ask more of a conversion.</summary>
    Strict,
}

/// <summary>
/// Whether an app profile requires verification (CONTEXT, ARCHITECTURE §6, ADR-0024): that the text before the caret
/// can be read.
/// </summary>
internal enum VerificationRequirement
{
    /// <summary><c>preferred</c>: where the text cannot be read, the profile's unverified threshold set decides.</summary>
    Preferred,

    /// <summary>
    /// <c>required</c>: where the text cannot be read, nothing converts (<see cref="NoActionReason.VerificationRequired"/>).
    /// </summary>
    Required,
}

/// <summary>
/// An application's profile (CONTEXT: app profile; ARCHITECTURE §6, ADR-0024), as far as the decision policy reads it: its
/// mode and whether it requires verification. Profiles are resolved per application in ticket 031; until then the engine
/// decides with the <see cref="Default"/> profile.
/// </summary>
/// <param name="Mode">Which pair of threshold sets decides.</param>
/// <param name="Verification">Whether a conversion requires that the text before the caret can be read.</param>
internal readonly record struct AppProfile(ProfileMode Mode, VerificationRequirement Verification)
{
    /// <summary>The profile of an application that no profile names (ARCHITECTURE §6): normal, verification preferred.</summary>
    internal static AppProfile Default { get; } = new(ProfileMode.Normal, VerificationRequirement.Preferred);

    /// <summary>
    /// The threshold set that decides (ARCHITECTURE §5.4 steps 7 and 10, ADR-0023): the mode's verified set where the text
    /// before the caret can be read, its unverified set where it cannot or where the as-typed core is in ALL CAPS. An
    /// unknown mode decides with the strict sets, and an unknown requirement requires verification: the safer side.
    /// </summary>
    /// <param name="canReadText">Whether the focus lets the text before the caret be read: the verified path.</param>
    /// <param name="isAllCaps">Whether the as-typed core is in ALL CAPS.</param>
    /// <returns>The set; <see langword="null"/> where the profile requires verification and the text cannot be read.</returns>
    internal ThresholdSetId? ThresholdSetFor(bool canReadText, bool isAllCaps)
    {
        if (!canReadText && Verification != VerificationRequirement.Preferred)
        {
            return null;
        }

        bool verified = canReadText && !isAllCaps;
        return Mode == ProfileMode.Normal
            ? verified ? ThresholdSetId.NormalVerified : ThresholdSetId.NormalUnverified
            : verified ? ThresholdSetId.StrictVerified : ThresholdSetId.StrictUnverified;
    }
}
