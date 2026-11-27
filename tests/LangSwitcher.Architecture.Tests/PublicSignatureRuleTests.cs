using LangSwitcher.Architecture.Tests.Fixtures.PublicSignatures;
using LangSwitcher.Architecture.Tests.Inspection;
using LangSwitcher.Architecture.Tests.Rules;

namespace LangSwitcher.Architecture.Tests;

/// <summary>Rule 8: positive tests on Platform.Abstractions and Core, a negative test on the fixture.</summary>
public sealed class PublicSignatureRuleTests
{
    [Theory]
    [InlineData(ProjectNames.PlatformAbstractions)]
    [InlineData(ProjectNames.Core)]
    public void Rule8_Holds(string assemblyName) =>
        RuleAssert.Holds(ApiRules.Rule8, CodeUnderTest.ProductAssembly(assemblyName));

    [Fact]
    public void Rule8_FailsOnTheFixture() => RuleAssert.Reports(
        ApiRules.Rule8,
        CodeUnderTest.Fixture(typeof(TakesIntPtr).Namespace!),
        [
            (typeof(TakesIntPtr), "System.IntPtr"),
            (typeof(ReturnsNint), "System.IntPtr"),
            (typeof(ExposesWin32Field), "Microsoft.Win32.SafeHandles.SafeWaitHandle"),
            (typeof(ExposesWin32InGenericProperty), "Microsoft.Win32.SafeHandles.SafeWaitHandle"),
            (typeof(ExposesWindowsTypeToSubclasses), "System.Windows.Input.ICommand"),
            (typeof(IExposesWindowsProjection), "Windows.Win32.Foundation.HWND"),
            (typeof(DerivesFromWin32Type), "Microsoft.Win32.SafeHandles.SafeHandleZeroOrMinusOneIsInvalid"),
            (typeof(ConstrainedToWin32Handle<>), "Microsoft.Win32.SafeHandles.SafeHandleZeroOrMinusOneIsInvalid"),
            (typeof(TakesIntPtrArray), "System.IntPtr"),
            (typeof(TakesIntPtrByRef), "System.IntPtr"),
            (typeof(WindowCallback), "System.IntPtr"),
            (typeof(RaisesWindowEvent), "System.IntPtr"),
            (typeof(Outer.NestedTakesIntPtr), "System.IntPtr"),
            (typeof(TakesNuint), "System.UIntPtr"),
            (typeof(ReturnsPointer), "System.Byte*"),
            (typeof(TakesFunctionPointer), "a function pointer"),
            (typeof(ExposesSafeHandle), "System.Runtime.InteropServices.SafeHandle"),
            (typeof(DerivesFromSafeHandle), "System.Runtime.InteropServices.SafeHandle"),
            (typeof(TakesHandleRef), "System.Runtime.InteropServices.HandleRef"),
        ],
        typeof(HidesIntPtr),
        typeof(HidesIntPtrFromOtherAssemblies),
        typeof(OuterClean),
        typeof(InternalTakesIntPtr),
        typeof(IReadsByReference),
        typeof(MarkedWithStructLayout));
}
