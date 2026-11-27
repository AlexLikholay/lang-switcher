using LangSwitcher.Architecture.Tests.Rules;

namespace LangSwitcher.Architecture.Tests;

internal static class RuleAssert
{
    /// <summary>Passes when <paramref name="rule"/> holds; otherwise fails listing every violation.</summary>
    public static void Holds<TSubject>(ArchitectureRule<TSubject> rule, TSubject subject)
    {
        IReadOnlyList<string> violations = rule.Check(subject);
        if (violations.Count > 0)
        {
            Assert.Fail($"{rule.Statement} — {violations.Count} violation(s) in {Describe(subject)}:{Environment.NewLine}{Format(violations)}");
        }
    }

    /// <summary>Asserts that <paramref name="rule"/> reports exactly the <paramref name="expected"/> violations.</summary>
    public static void ReportsExactly<TSubject>(ArchitectureRule<TSubject> rule, TSubject subject, params string[] expected)
    {
        IReadOnlyList<string> violations = rule.Check(subject);
        Assert.True(
            violations.Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal)),
            $"{rule.Statement} — on {Describe(subject)}, expected:{Environment.NewLine}{Format(expected)}{Environment.NewLine}"
            + $"but reported:{Environment.NewLine}{Format(violations)}");
    }

    /// <summary>
    /// Asserts that <paramref name="rule"/> fails on <paramref name="subject"/>, that a violation names each offending
    /// type together with its forbidden reference, and that no violation names a <paramref name="clean"/> type.
    /// </summary>
    public static void Reports<TSubject>(
        ArchitectureRule<TSubject> rule,
        TSubject subject,
        IEnumerable<(Type Offender, string Reference)> offences,
        params Type[] clean)
    {
        (Type Offender, string Reference)[] expected = [.. offences];
        Assert.NotEmpty(expected);

        IReadOnlyList<string> violations = rule.Check(subject);
        string reported = $"{Environment.NewLine}Reported:{Environment.NewLine}{Format(violations)}";

        foreach ((Type offender, string reference) in expected)
        {
            Assert.True(
                violations.Any(v => IsAbout(v, offender) && v.Contains(reference, StringComparison.Ordinal)),
                $"{rule.Statement} — expected a violation naming {NameOf(offender)} and {reference}.{reported}");
        }

        foreach (Type type in clean)
        {
            Assert.False(
                violations.Any(v => IsAbout(v, type)),
                $"{rule.Statement} — {NameOf(type)} is clean but was reported.{reported}");
        }
    }

    /// <summary>
    /// API-rule violations start with the full name of the offending type, followed by a space, a member (".") or a
    /// nested type ("+"), so that e.g. <c>RunsTask</c> does not match a violation of <c>RunsTaskWithResult</c>.
    /// </summary>
    private static bool IsAbout(string violation, Type type)
    {
        string name = NameOf(type);
        return violation.Length > name.Length
            && violation.StartsWith(name, StringComparison.Ordinal)
            && violation[name.Length] is ' ' or '.' or '+';
    }

    private static string NameOf(Type type) => type.FullName ?? type.Name;

    private static string Describe(object? subject) => subject is IEnumerable<object> items
        ? string.Join(", ", items)
        : subject?.ToString() ?? "(nothing)";

    private static string Format(IEnumerable<string> lines)
    {
        string text = string.Join(Environment.NewLine, lines.Select(line => "  - " + line));
        return text.Length == 0 ? "  (none)" : text;
    }
}
