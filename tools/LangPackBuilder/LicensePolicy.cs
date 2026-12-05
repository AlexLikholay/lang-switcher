namespace LangPackBuilder;

/// <summary>
/// The licence policy (CONTEXT, ADR-0018, ticket 043): a source goes into a pack only with a licence that is a known SPDX
/// id, carries no NC or ND terms, and with both its NC and ND flags declared false. "Known" means listed here: a licence
/// that is not is refused, so adding one is a reviewed change to this table.
/// </summary>
public static class LicensePolicy
{
    [Flags]
    private enum Terms
    {
        None = 0,
        NonCommercial = 1,
        NoDerivatives = 2,
    }

    /// <summary>
    /// SPDX ids (exact, as the SPDX licence list spells them) with the NC and ND terms they carry, and (ticket 045) the
    /// <c>LicenseRef-</c> ids of sources whose licence the SPDX list has no id for, each with its terms read here.
    /// </summary>
    private static readonly Dictionary<string, Terms> _licenses = new(StringComparer.Ordinal)
    {
        // The Lebedev Russian Hunspell dictionary: BSD-3-Clause wording plus "Modified versions must be clearly marked as
        // such" (the pack's attribution marks it as expanded). Human task H5 checks the wording before the ru pack ships.
        ["LicenseRef-Lebedev"] = Terms.None,

        // SCOWL and the en_US Hunspell dictionary made from it: Kevin Atkinson's permission notice ("Permission to use,
        // copy, modify, distribute and sell ... for any purpose ... without fee", notice kept), public-domain sources, and
        // the Ispell affix file under its BSD licence (README_en_US.txt).
        ["LicenseRef-SCOWL"] = Terms.None,

        // Tatoeba's sentences (ticket 051, an evaluation corpus): Creative Commons Attribution 2.0 France, which the SPDX
        // list has no id for; attribution only, no NC or ND terms (https://creativecommons.org/licenses/by/2.0/fr/).
        ["LicenseRef-CC-BY-2.0-FR"] = Terms.None,

        ["0BSD"] = Terms.None,
        ["Apache-2.0"] = Terms.None,
        ["BSD-2-Clause"] = Terms.None,
        ["BSD-3-Clause"] = Terms.None,
        ["CC0-1.0"] = Terms.None,
        ["CC-BY-3.0"] = Terms.None,
        ["CC-BY-4.0"] = Terms.None,
        ["CC-BY-SA-3.0"] = Terms.None,
        ["CC-BY-SA-4.0"] = Terms.None,
        ["CC-BY-NC-3.0"] = Terms.NonCommercial,
        ["CC-BY-NC-4.0"] = Terms.NonCommercial,
        ["CC-BY-NC-SA-3.0"] = Terms.NonCommercial,
        ["CC-BY-NC-SA-4.0"] = Terms.NonCommercial,
        ["CC-BY-ND-3.0"] = Terms.NoDerivatives,
        ["CC-BY-ND-4.0"] = Terms.NoDerivatives,
        ["CC-BY-NC-ND-3.0"] = Terms.NonCommercial | Terms.NoDerivatives,
        ["CC-BY-NC-ND-4.0"] = Terms.NonCommercial | Terms.NoDerivatives,
        ["GPL-2.0-only"] = Terms.None,
        ["GPL-2.0-or-later"] = Terms.None,
        ["GPL-3.0-only"] = Terms.None,
        ["GPL-3.0-or-later"] = Terms.None,
        ["ISC"] = Terms.None,
        ["LGPL-2.1-only"] = Terms.None,
        ["LGPL-2.1-or-later"] = Terms.None,
        ["LGPL-3.0-only"] = Terms.None,
        ["LGPL-3.0-or-later"] = Terms.None,
        ["MIT"] = Terms.None,
        ["MPL-1.1"] = Terms.None,
        ["MPL-2.0"] = Terms.None,
        ["ODbL-1.0"] = Terms.None,
        ["Unlicense"] = Terms.None,
    };

    /// <summary>
    /// Licences that pass the policy but whose wording awaits a legal check before a pack with them ships (ticket 046
    /// marks them in the pack report), with the task that checks them.
    /// </summary>
    private static readonly Dictionary<string, string> _pendingChecks = new(StringComparer.Ordinal)
    {
        ["LicenseRef-Lebedev"] = "human task H5",
    };

    /// <summary>The task that checks a licence's wording before its pack ships, or null when none is pending.</summary>
    public static string? PendingCheck(string license) => _pendingChecks.GetValueOrDefault(license);

    /// <summary>What keeps a source with these declarations out of a pack, one clause each; empty when it may go in.</summary>
    public static IEnumerable<string> Problems(string? license, bool? nonCommercial, bool? noDerivatives)
    {
        if (string.IsNullOrWhiteSpace(license))
        {
            yield return "it has no licence";
        }
        else if (!_licenses.TryGetValue(license, out Terms terms))
        {
            yield return $"it names an unknown SPDX licence id '{license}' (known ids: LicensePolicy in tools/LangPackBuilder)";
        }
        else
        {
            if (terms.HasFlag(Terms.NonCommercial))
            {
                yield return $"its licence {license} carries non-commercial (NC) terms; NC sources are not allowed in a pack (ADR-0018)";
            }

            if (terms.HasFlag(Terms.NoDerivatives))
            {
                yield return $"its licence {license} carries no-derivatives (ND) terms; ND sources are not allowed in a pack (ADR-0018)";
            }
        }

        if (nonCommercial is null)
        {
            yield return "it does not declare 'nonCommercial'";
        }
        else if (nonCommercial.Value)
        {
            yield return "its terms are non-commercial (NC); NC sources are not allowed in a pack (ADR-0018)";
        }

        if (noDerivatives is null)
        {
            yield return "it does not declare 'noDerivatives'";
        }
        else if (noDerivatives.Value)
        {
            yield return "its terms are no-derivatives (ND); ND sources are not allowed in a pack (ADR-0018)";
        }
    }
}
