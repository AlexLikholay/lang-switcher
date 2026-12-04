namespace LangPackBuilder;

/// <summary>
/// The licence policy (CONTEXT, ADR-0018, ticket 043): a source goes into a pack only with a licence that is a known SPDX
/// id, carries no NC or ND terms, and with both its NC and ND flags declared false. "Known" means listed here: a licence
/// that is not is refused, so adding one is a reviewed change to this table.
/// </summary>
internal static class LicensePolicy
{
    [Flags]
    private enum Terms
    {
        None = 0,
        NonCommercial = 1,
        NoDerivatives = 2,
    }

    /// <summary>SPDX ids (exact, as the SPDX licence list spells them) with the NC and ND terms they carry.</summary>
    private static readonly Dictionary<string, Terms> _licenses = new(StringComparer.Ordinal)
    {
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
