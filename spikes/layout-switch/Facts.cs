using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using Microsoft.Win32;

namespace LayoutSwitchSpike;

/// <summary>
/// The foreground window, the window with the keyboard focus (<c>GetGUIThreadInfo</c> of the foreground window's
/// thread) and their threads, read as <see cref="WindowsLayoutService"/> reads them (ADR-0031), plus the thread that
/// really owns the foreground window, which differs for a console window (<see cref="ConsoleOwner"/>). Content-free.
/// </summary>
internal readonly record struct FocusFacts(
    nint Foreground, uint ForegroundThread, uint ForegroundProcess, nint Focus, uint FocusThread, uint Flags, uint RealForegroundThread)
{
    internal bool HasFocusWindow => Focus != 0 && FocusThread != 0;

    /// <summary>The thread <c>SwitchToAsync</c> posts to and confirms on: the focus window's, else the foreground window's.</summary>
    internal uint TargetThread => HasFocusWindow ? FocusThread : ForegroundThread;

    /// <summary>
    /// The thread whose layout the spike watches: <see cref="TargetThread"/>, except for a console window, whose real
    /// owner is a thread of conhost (<c>GetWindowThreadProcessId</c> names one of the client's threads, without a layout).
    /// </summary>
    internal uint ObservedThread => HasFocusWindow ? FocusThread : RealForegroundThread;

    /// <summary>The window the requests go to: the focus window, else the foreground window (as <c>SwitchToAsync</c>).</summary>
    internal nint TargetWindow => HasFocusWindow ? Focus : Foreground;

    internal bool OnForegroundThread => !HasFocusWindow || FocusThread == ForegroundThread;

    /// <summary>The foreground thread is in a menu loop (a menu bar or a menu activated, for one by a lone Alt).</summary>
    internal bool InMenuMode => (Flags & (Native.GuiInMenuMode | Native.GuiSystemMenuMode | Native.GuiPopupMenuMode)) != 0;

    internal static unsafe FocusFacts Read()
    {
        nint foreground = Native.GetForegroundWindow();
        if (foreground == 0)
        {
            return default;
        }

        uint thread = Native.GetWindowThreadProcessId(foreground, out uint process);
        var info = new Native.GuiThreadInfo { Size = (uint)sizeof(Native.GuiThreadInfo) };
        bool read = thread != 0 && Native.GetGuiThreadInfo(thread, &info);
        nint focus = read ? info.Focus : 0;
        uint focusThread = focus != 0 ? Native.GetWindowThreadProcessId(focus, out _) : 0;
        uint real = Native.ClassNameOf(foreground) == ConsoleOwner.ConsoleWindowClass ? ConsoleOwner.ThreadOf(foreground) : 0;
        return new FocusFacts(foreground, thread, process, focus, focusThread, read ? info.Flags : 0, real != 0 ? real : thread);
    }
}

/// <summary>
/// The real owner thread of a classic console window. <c>GetWindowThreadProcessId</c> names the console's client
/// (cmd.exe and one of its threads, whose <c>GetKeyboardLayout</c> is 0), while the window belongs to a thread of
/// conhost.exe, which has the layout (measured in this spike); <c>EnumThreadWindows</c> finds it.
/// </summary>
internal static unsafe class ConsoleOwner
{
    internal const string ConsoleWindowClass = "ConsoleWindowClass";

    private static readonly ConcurrentDictionary<nint, uint> _owners = new();

    internal static uint ThreadOf(nint window)
    {
        if (_owners.TryGetValue(window, out uint known))
        {
            return known;
        }

        uint found = Find(window);
        if (found != 0)
        {
            _owners[window] = found;
        }

        return found;
    }

    private static uint Find(nint window)
    {
        foreach (Process process in Process.GetProcessesByName("conhost"))
        {
            using (process)
            {
                try
                {
                    foreach (ProcessThread thread in process.Threads)
                    {
                        if (Owns((uint)thread.Id, window))
                        {
                            return (uint)thread.Id;
                        }
                    }
                }
                catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
                {
                    // The process ended meanwhile.
                }
            }
        }

        return 0;
    }

    private static bool Owns(uint thread, nint window)
    {
        var search = new Search { Window = window };
        _ = Native.EnumThreadWindows(thread, &Match, (nint)(&search));
        return search.Found != 0;
    }

    [UnmanagedCallersOnly]
    private static int Match(nint window, nint parameter)
    {
        var search = (Search*)parameter;
        if (window != search->Window)
        {
            return 1;
        }

        search->Found = 1;
        return 0;
    }

    private struct Search
    {
        internal nint Window;
        internal int Found;
    }
}

/// <summary>Threads, their processes and layouts.</summary>
internal static unsafe class Threads
{
    /// <summary>The active layout of a thread (the 32 significant bits of its HKL); 0 for no thread.</summary>
    internal static uint LayoutOf(uint thread) => thread == 0 ? 0 : (uint)Native.GetKeyboardLayout(thread);

    /// <summary>
    /// The process a thread really belongs to: <c>GetWindowThreadProcessId</c> names a console window's client process
    /// (cmd.exe), while its window and thread are conhost's.
    /// </summary>
    internal static uint ProcessOf(uint thread)
    {
        nint handle = thread == 0 ? 0 : Native.OpenThread(Native.ThreadQueryLimitedInformation, false, thread);
        if (handle == 0)
        {
            return 0;
        }

        try
        {
            return Native.GetProcessIdOfThread(handle);
        }
        finally
        {
            _ = Native.CloseHandle(handle);
        }
    }

    internal static string ProcessName(uint processId)
    {
        if (processId == 0)
        {
            return "?";
        }

        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return "?";
        }
    }

    /// <summary>How many threads of a process have a layout, and how many of them have <paramref name="hkl"/>.</summary>
    internal static (int With, int Total) Following(uint processId, uint hkl)
    {
        if (processId == 0)
        {
            return (0, 0);
        }

        try
        {
            using var process = Process.GetProcessById((int)processId);
            int with = 0;
            int total = 0;
            foreach (ProcessThread thread in process.Threads)
            {
                uint layout = LayoutOf((uint)thread.Id);
                if (layout == 0)
                {
                    continue;
                }

                total++;
                if (layout == hkl)
                {
                    with++;
                }
            }

            return (with, total);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return (0, 0);
        }
    }

    /// <summary>
    /// The mandatory integrity level of a process (0x1000 low, 0x2000 medium, 0x3000 high), or null when its token
    /// cannot be read (an elevated process's, from a medium one).
    /// </summary>
    internal static int? IntegrityLevelOf(uint processId)
    {
        nint process = processId == 0 ? 0 : Native.OpenProcess(Native.ProcessQueryLimitedInformation, false, processId);
        if (process == 0)
        {
            return null;
        }

        try
        {
            if (!Native.OpenProcessToken(process, Native.TokenQuery, out nint token))
            {
                return null;
            }

            try
            {
                byte* buffer = stackalloc byte[128];
                if (!Native.GetTokenInformation(token, Native.TokenIntegrityLevel, buffer, 128, out _))
                {
                    return null;
                }

                // TOKEN_MANDATORY_LABEL: the label's SID pointer comes first.
                nint sid = *(nint*)buffer;
                byte count = *Native.GetSidSubAuthorityCount(sid);
                return count == 0 ? null : (int)*Native.GetSidSubAuthority(sid, (uint)(count - 1));
            }
            finally
            {
                _ = Native.CloseHandle(token);
            }
        }
        finally
        {
            _ = Native.CloseHandle(process);
        }
    }
}

/// <summary>An installed layout: its HKL (32 significant bits), the product's <see cref="LayoutId"/> and pack language.</summary>
internal sealed record SpikeLayout(uint Hkl, LayoutId Id, string Language)
{
    public override string ToString() => $"{Language} {Hkl:X8}";
}

/// <summary>
/// The session's layouts with the ids <see cref="WindowsLayoutService.Installed"/> gives them: both are in the order of
/// <c>GetKeyboardLayoutList</c>.
/// </summary>
internal sealed unsafe class InstalledLayouts
{
    internal InstalledLayouts(WindowsLayoutService service)
    {
        uint[] handles = Session();
        IReadOnlyList<LayoutInfo> installed = service.Installed;
        if (handles.Length != installed.Count)
        {
            throw new InvalidOperationException($"The session has {handles.Length} layouts, the service {installed.Count}: the list changed meanwhile.");
        }

        All = [.. handles.Select((hkl, index) => new SpikeLayout(hkl, installed[index].Id, installed[index].Language))];
    }

    internal IReadOnlyList<SpikeLayout> All { get; }

    /// <summary>The layouts loaded in the session now (<c>GetKeyboardLayoutList</c>).</summary>
    internal static uint[] Session()
    {
        int count = Native.GetKeyboardLayoutList(0, null);
        var handles = new nint[count + 8];
        int copied;
        fixed (nint* list = handles)
        {
            copied = Native.GetKeyboardLayoutList(handles.Length, list);
        }

        return [.. handles.Take(copied).Select(handle => (uint)handle)];
    }

    internal SpikeLayout? Find(uint hkl) => All.FirstOrDefault(layout => layout.Hkl == hkl);

    internal string Name(uint hkl) => hkl == 0 ? "none" : Find(hkl)?.ToString() ?? $"not installed {hkl:X8}";

    /// <summary>The layout after <paramref name="current"/> in the list; the first for a layout not in it.</summary>
    internal SpikeLayout Next(uint current)
    {
        int index = All.ToList().FindIndex(layout => layout.Hkl == current);
        return All[(index + 1) % All.Count];
    }

    internal bool Unchanged() => Session().SequenceEqual(All.Select(layout => layout.Hkl));

    public override string ToString() => string.Join(", ", All.Select(layout => $"{layout} = {layout.Id.Value}"));
}

/// <summary>"Let me use a different input method for each app window" (<c>SPI_*THREADLOCALINPUTSETTINGS</c>).</summary>
internal static unsafe class PerAppInputSetting
{
    internal static bool Get()
    {
        int value = 0;
        return Native.SystemParametersInfo(Native.GetThreadLocalInputSettings, 0, &value, 0) && value != 0;
    }

    /// <summary>Sets it for this session only (<c>SPIF_SENDCHANGE</c>, no <c>SPIF_UPDATEINIFILE</c>); true when it took.</summary>
    internal static bool Set(bool on) =>
        Native.SystemParametersInfo(Native.SetThreadLocalInputSettings, 0, (void*)(nint)(on ? 1 : 0), Native.SendChange) && Get() == on;

    internal static string Describe(bool on) => on ? "on" : "off";
}

/// <summary>
/// The user's switch hotkeys, <c>HKCU\Keyboard Layout\Toggle</c>: "1" Left Alt+Shift, "2" Ctrl+Shift, "3" none, "4"
/// the grave accent (Thai). "Language Hotkey" switches input languages, "Layout Hotkey" layouts within one language;
/// "Hotkey" is the older name of the language hotkey.
/// </summary>
internal static class SwitchHotkeys
{
    private const string Toggle = @"Keyboard Layout\Toggle";

    internal static (string? Hotkey, string? Language, string? Layout) Read()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(Toggle);
        return (key?.GetValue("Hotkey") as string, key?.GetValue("Language Hotkey") as string, key?.GetValue("Layout Hotkey") as string);
    }

    internal static string Describe(string? value) => value switch
    {
        "1" => "Left Alt+Shift",
        "2" => "Ctrl+Shift",
        "3" => "none",
        "4" => "grave accent",
        null => "not set",
        _ => $"unknown ({value})",
    };

    /// <summary>
    /// The chord that switches the input language: the "Language Hotkey", else "Hotkey", else Windows' default (Left
    /// Alt+Shift, which the self-test checks); null when the user has none.
    /// </summary>
    internal static Chord? LanguageChord()
    {
        (string? hotkey, string? language, _) = Read();
        return (language ?? hotkey ?? "1") switch
        {
            "1" => Chord.AltShift,
            "2" => Chord.CtrlShift,
            _ => null,
        };
    }

    internal static string Summary()
    {
        (string? hotkey, string? language, string? layout) = Read();
        return $"HKCU\\{Toggle}: Hotkey {Describe(hotkey)}, Language Hotkey {Describe(language)}, Layout Hotkey {Describe(layout)}";
    }
}

/// <summary>The Windows build the spike runs on.</summary>
internal static class WindowsBuild
{
    internal static string Describe()
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        return key is null
            ? Environment.OSVersion.VersionString
            : string.Create(CultureInfo.InvariantCulture, $"Windows {key.GetValue("DisplayVersion")} build {key.GetValue("CurrentBuild")}.{key.GetValue("UBR")}");
    }
}
