using LangSwitcher.Architecture.Tests.Fixtures.FileSystem;
using LangSwitcher.Architecture.Tests.Fixtures.MemoryMappedFiles;
using LangSwitcher.Architecture.Tests.Fixtures.Networking;
using LangSwitcher.Architecture.Tests.Fixtures.OsCalls;
using LangSwitcher.Architecture.Tests.Fixtures.Output;
using LangSwitcher.Architecture.Tests.Fixtures.PInvoke;
using LangSwitcher.Architecture.Tests.Fixtures.Threads;
using LangSwitcher.Architecture.Tests.Inspection;
using LangSwitcher.Architecture.Tests.Rules;

namespace LangSwitcher.Architecture.Tests;

/// <summary>Rule 6, one part at a time: positive tests on Core, negative tests on the fixtures of that part.</summary>
public sealed class CoreApiRuleTests
{
    private static CodeUnderTest Core => CodeUnderTest.ProductAssembly(ProjectNames.Core);

    [Fact]
    public void Rule6_Networking_HoldsForCore() => RuleAssert.Holds(ApiRules.Rule6Networking, Core);

    [Fact]
    public void Rule6_Networking_FailsOnTheFixture() => RuleAssert.Reports(
        ApiRules.Rule6Networking,
        CodeUnderTest.Fixture(typeof(UsesHttpClient).Namespace!),
        [
            (typeof(UsesHttpClient), "System.Net.Http.HttpClient"),
            (typeof(UsesDns), "System.Net.Dns"),
        ],
        typeof(UsesUriOnly));

    [Fact]
    public void Rule6_FileSystem_HoldsForCore() => RuleAssert.Holds(ApiRules.Rule6FileSystem, Core);

    [Fact]
    public void Rule6_FileSystem_FailsOnTheFixture() => RuleAssert.Reports(
        ApiRules.Rule6FileSystem,
        CodeUnderTest.Fixture(typeof(ReadsFile).Namespace!),
        [
            (typeof(ReadsFile), "\"System.IO.File\""),
            (typeof(EnumeratesDirectory), "\"System.IO.Directory\""),
            (typeof(OpensFileStream), "\"System.IO.FileStream\""),
            (typeof(BuildsPath), "\"System.IO.Path\""),
            (typeof(WritesTextFile), "\"System.IO.StreamWriter\""),
        ],
        typeof(UsesMemoryStream));

    [Fact]
    public void Rule6_MemoryMappedFiles_HoldsForCore() => RuleAssert.Holds(ApiRules.Rule6MemoryMappedFiles, Core);

    [Fact]
    public void Rule6_MemoryMappedFiles_FailsOnTheFixture() => RuleAssert.Reports(
        ApiRules.Rule6MemoryMappedFiles,
        CodeUnderTest.Fixture(typeof(MapsMemory).Namespace!),
        [(typeof(MapsMemory), "System.IO.MemoryMappedFiles.MemoryMappedFile")],
        typeof(UsesArray));

    [Fact]
    public void Rule6_Threads_HoldsForCore() => RuleAssert.Holds(ApiRules.Rule6Threads, Core);

    [Fact]
    public void Rule6_Threads_FailsOnTheFixture() => RuleAssert.Reports(
        ApiRules.Rule6Threads,
        CodeUnderTest.Fixture(typeof(CreatesThread).Namespace!),
        [
            (typeof(CreatesThread), "\"System.Threading.Thread\""),
            (typeof(QueuesToThreadPool), "\"System.Threading.ThreadPool\""),
            (typeof(RunsTask), "System.Threading.Tasks.Task.Run"),
            (typeof(RunsTaskWithResult), "System.Threading.Tasks.Task.Run"),
            (typeof(StartsTask), "System.Threading.Tasks.Task.Start"),
            (typeof(StartsFactoryTask), "\"System.Threading.Tasks.TaskFactory\""),
            (typeof(RunsParallelLoop), "\"System.Threading.Tasks.Parallel\""),
            (typeof(StartsThreadingTimer), "\"System.Threading.Timer\""),
            (typeof(StartsTimersTimer), "\"System.Timers.Timer\""),
        ],
        typeof(AwaitsTasks));

    [Fact]
    public void Rule6_OsCalls_HoldsForCore() => RuleAssert.Holds(ApiRules.Rule6OsCalls, Core);

    [Fact]
    public void Rule6_OsCalls_FailsOnTheFixture() => RuleAssert.Reports(
        ApiRules.Rule6OsCalls,
        CodeUnderTest.Fixture(typeof(LoadsNativeLibrary).Namespace!),
        [
            (typeof(LoadsNativeLibrary), "\"System.Runtime.InteropServices.NativeLibrary\""),
            (typeof(AllocatesNativeMemory), "\"System.Runtime.InteropServices.Marshal\""),
            (typeof(StartsProcess), "\"System.Diagnostics.Process\""),
            (typeof(UsesWin32Handle), "\"Microsoft.Win32.SafeHandles.SafeWaitHandle\""),
            (typeof(UsesWindowsProjection), "\"Windows.Win32.Foundation.HWND\""),
        ],
        typeof(UsesMemoryMarshal));

    [Fact]
    public void Rule6_Output_HoldsForCore() => RuleAssert.Holds(ApiRules.Rule6Output, Core);

    [Fact]
    public void Rule6_Output_FailsOnTheFixture() => RuleAssert.Reports(
        ApiRules.Rule6Output,
        CodeUnderTest.Fixture(typeof(WritesToConsole).Namespace!),
        [
            (typeof(WritesToConsole), "\"System.Console\""),
            (typeof(WritesTrace), "\"System.Diagnostics.Trace\""),
            (typeof(UsesTraceSource), "\"System.Diagnostics.TraceSource\""),
            (typeof(EmitsEvents), "\"System.Diagnostics.Tracing.EventSource\""),
            (typeof(RecordsMetrics), "\"System.Diagnostics.Metrics.Meter\""),
            (typeof(StartsActivity), "\"System.Diagnostics.ActivitySource\""),
        ],
        typeof(AssertsInvariant));

    [Fact]
    public void Rule6_PInvoke_HoldsForCore() => RuleAssert.Holds(ApiRules.Rule6PInvoke, Core);

    [Fact]
    public void Rule6_PInvoke_FailsOnTheFixture() => RuleAssert.Reports(
        ApiRules.Rule6PInvoke,
        CodeUnderTest.Fixture(typeof(CallsUser32ViaDllImport).Namespace!),
        [
            (typeof(CallsUser32ViaDllImport), "[DllImport"),
            (typeof(CallsUser32ViaLibraryImport), "[LibraryImport"),
        ],
        typeof(StaysManaged));
}
