using LangSwitcher.Platform.Abstractions;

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
/// Whether automatic correction may run where the focus has no positive evidence of no password field (ADR-0024, ticket
/// 031): <c>passwordUnknown</c> of an app profile.
/// </summary>
internal enum PasswordUnknownPolicy
{
    /// <summary><c>block</c>, the default: no automatic correction (<see cref="NoActionReason.PasswordUnknown"/>).</summary>
    Block,

    /// <summary><c>allow</c>: the application is trusted to report its password fields; automatic correction runs.</summary>
    Allow,
}

/// <summary>
/// The quirks of an application (ARCHITECTURE §6, ticket 031): what it does that the engine must allow for. Carried as data
/// for the tickets that act on them (098: injection hardening).
/// </summary>
[Flags]
internal enum AppQuirks
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary><c>word.autocorrect</c>: Microsoft Word corrects text on Space itself (AutoCorrect).</summary>
    WordAutoCorrect = 1,
}

/// <summary>
/// An application's profile (CONTEXT: app profile; ARCHITECTURE §6, ADR-0008, ADR-0024): its mode and whether it requires
/// verification, which the decision policy reads; whether it allows automatic correction where the password status is
/// unknown; whether it disables the application (<c>mode: disabled</c>, the engine's <c>Excluded</c> state); its quirks.
/// Resolved per application by process name (<see cref="AppProfiles"/>, ticket 031).
/// </summary>
/// <param name="Mode">Which pair of threshold sets decides.</param>
/// <param name="Verification">Whether a conversion requires that the text before the caret can be read.</param>
/// <param name="PasswordUnknown">Whether automatic correction may run where the password status is unknown.</param>
/// <param name="IsDisabled">Whether the profile disables the application (<c>mode: disabled</c>).</param>
/// <param name="Quirks">The application's quirks.</param>
internal readonly record struct AppProfile(
    ProfileMode Mode,
    VerificationRequirement Verification,
    PasswordUnknownPolicy PasswordUnknown = PasswordUnknownPolicy.Block,
    bool IsDisabled = false,
    AppQuirks Quirks = AppQuirks.None)
{
    /// <summary>
    /// The profile of an application that no profile names (ARCHITECTURE §6): normal, verification preferred, an unknown
    /// password status blocks.
    /// </summary>
    internal static AppProfile Default { get; } = new(ProfileMode.Normal, VerificationRequirement.Preferred);

    /// <summary>
    /// Whether automatic correction may run in a focus with this password status (ADR-0024): only with positive evidence of
    /// no password field, or with none either way where the profile allows it. An unknown policy blocks: the safer side.
    /// </summary>
    /// <param name="status">The focus's password status.</param>
    /// <returns>Whether it may.</returns>
    internal bool AllowsAutomaticCorrection(PasswordStatus status) =>
        status == PasswordStatus.NotPassword || (status == PasswordStatus.Unknown && PasswordUnknown == PasswordUnknownPolicy.Allow);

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
