using System.Reflection;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

/// <summary>
/// The diagnostics port can carry no typed content: every parameter is an enum (as a generic parameter constrained to
/// struct and Enum) or a number. An allow-list, so that a later string, char, span or object parameter fails here.
/// </summary>
public sealed class DiagnosticsSinkTests
{
    private static readonly Type[] _numericTypes = [typeof(int), typeof(long), typeof(double), typeof(TimeSpan)];

    [Fact]
    public void NoMethodAcceptsAString()
    {
        MethodInfo[] methods = typeof(IDiagnosticsSink).GetMethods();
        Assert.NotEmpty(methods);

        foreach (ParameterInfo parameter in methods.SelectMany(m => m.GetParameters()))
        {
            Assert.True(
                IsEnumOnly(parameter.ParameterType) || _numericTypes.Contains(parameter.ParameterType),
                $"{parameter.Member.Name}({parameter.ParameterType} {parameter.Name}) may carry content: only enums and numbers are allowed");
        }
    }

    private static bool IsEnumOnly(Type type) =>
        type.IsGenericMethodParameter
        && type.GenericParameterAttributes.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint)
        && type.GetGenericParameterConstraints().Contains(typeof(Enum));
}
