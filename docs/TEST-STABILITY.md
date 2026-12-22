# Test stability: the self-check for new and changed tests

Read this when a ticket adds or changes a test. One green CI run proves little: a test that fails in 1–3 % of runs passes a
single run 97–99 % of the time. Every intermittent failure that tickets 005–009 found had passed its own CI, and each was
found only by `flake-rate.yml` repeating the run 100 times. This page lists the causes found then, as checks, and how many
repeated runs a new test needs before its pull request.

## 1. Check each new or changed test

Go through every check below for each new or changed test. The step is done when the report names the checks that apply
and says how each is met.

| Check | What a stable test does | Seen in |
|---|---|---|
| **Start before subscribe** | A component that starts its own threads in its constructor may publish before a handler is added. Read its current state after subscribing (`Current`), as the engine does (ticket 021). | 008 (`WithoutUia_…`) |
| **Published is not idle** | A worker publishes, then finishes its turn. Before the next step, wait for the state that step needs (the worker free, the queue empty), not only for the publication. | 008 (`Started` returned while the UIA thread was busy) |
| **Timing bounds run alone** | A test that holds a wall-clock budget runs in its project's non-parallel collection (`KeyboardInputCollection` in `Platform.Windows.Tests`, a `TimingCollection` elsewhere), after the parallel tests, and with no other test project beside it: `Platform.Windows.Tests` and `E2E.Tests` run `Alone`, a `TimingCollection` takes the session with `TestRunLock.Alone()`. The budget stays as the ticket set it. | 005, 071, 008, 009 (`CharModelBenchmarkTests` beside other projects in 211 of 500 rounds) |
| **Allocation counts run alone** | `GC.GetAllocatedBytesForCurrentThread` also counts the unused rest of the thread's 8 KB allocation quantum when a collection takes the context back, and `GC.CollectionCount` counts a background collection only once it ends. A test that asserts no allocation runs where nothing else in the process allocates (a timing collection). | 009 (`ALookup_AllocatesNothing`) |
| **No build residue** | The compiler server (`VBCSCompiler`) goes on using CPU after a build. CI stops it after the build step (`dotnet build-server shutdown`); do the same before measuring locally. | 009 (beside the E2E sessions in 68 of 100 runs) |
| **Spread repeats in time** | Rounds or attempts whose median is asserted are spaced so that each one meets its own moment. Five attempts of 0.5 ms back to back share one burst of load. | 008 (`NonBlockingTests`) |
| **Cold first paths** | The first call of its kind in a process (a UIA client, a first read through a control, a RichEdit's first copy) can take ten times longer or more. Warm it in the setup, unmeasured, and note the cold path for the product's tickets (075, 100); or measure the cold path on purpose. | 007, 008 |
| **Leave the session as found** | A test that changes the session (keyboard layouts loaded or unloaded, hooks, clipboard, foreground, a hung window) restores it, and the tests that run after it are checked. Ordering across test projects counts: `E2E.Tests` before or after `Platform.Windows.Tests`. | 007 (Russian unloaded by E2E) |
| **The last input before a window comes to the front** | Windows lets a process bring a window of its own to the front only shortly after the process started or once it had the last input. A test that activates a window sends its test window a key first, or it fails when it is the first of a process that waited for the other projects. | 106 (`TrayLanguageTests` in every full run on the dev machine, never alone) |
| **Fakes keep their own time** | A fake's scheduled action has a deadline margin that holds under load. The thread pool and its timers are shared with every parallel test of the process. | 008 (`ClipboardBridgeTests`) |
| **Record before publish** | A counter or diagnostic that a handler may read is recorded before the publication raises the handlers. Code that breaks this rule is a defect: write a test that fails first. | 008 (`ChangeFoundByPolling`) |
| **Failures name their cause** | Each wait and each assertion on asynchronous or timed behaviour fails with a message that gives the state needed to name a cause: what was asked and when, what each thread was doing, the diagnostics counted, how long each step took. Content-free (ADR-0011). A failure that says only "timed out" costs a CI round to diagnose. Desktop tests add what the machine did (`MachineActivity`), the window's thread (`WindowThreadPing`) and the process's pauses (`ProcessPauses`). | 007, 008, 009 |

## 2. Repeat the run before the pull request

| New or changed tests | Repeated runs | Done when |
|---|---|---|
| In `Core`, `LanguagePacks`, `UserData`, `Platform.Fake` and other projects that run on Linux | The project's test DLL 10 times in the cloud container, with another test project running beside it as load (xUnit v3 in-process runner, `-class` for the new classes) | 10 of 10 green |
| Timing-bound or multi-threaded, or in `Platform.Windows.Tests`, `E2E.Tests` or `App.Tests` | `flake-rate.yml` on demand on the working branch: `project` and `filter` on the new tests, 50 `windows-latest` runs; 20 `ubuntu-latest` runs as well for a project that runs on both | 0 failures; the run is recorded in the ticket |

A failure in a repeated run is diagnosed until its cause is named, then fixed: in the setup if the setup is wrong, in the
code with a test that fails first if it is a defect. The run is repeated after the fix. Re-running until a run comes up
green is not a result, and neither is a loosened threshold (CLAUDE.md, hard rules).

While the repository is public, its hosted runners cost nothing; a filtered `flake-rate` run takes about 15–20 minutes. If
the repository is private again, state the minutes a run costs before triggering it.
