namespace LangSwitcher.Architecture.Tests.Rules;

/// <summary>
/// A rule of ARCHITECTURE §3 / ADR-0020 as listed in ticket 002: its statement, and a check that returns one message
/// per violation, naming the offending type or reference (empty when the rule holds).
/// </summary>
internal sealed class ArchitectureRule<TSubject>(string statement, Func<TSubject, IReadOnlyList<string>> check)
{
    public string Statement { get; } = statement;

    public IReadOnlyList<string> Check(TSubject subject) => check(subject);

    public override string ToString() => Statement;
}
