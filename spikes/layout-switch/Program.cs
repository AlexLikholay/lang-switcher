using System.Globalization;
using LayoutSwitchSpike;

// Throwaway spike of ticket 017 (README.md): WM_INPUTLANGCHANGEREQUEST through the product's SwitchToAsync, and the
// emulated switch hotkey, measured in real applications.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

return args.Length == 0
    ? Modes.Usage()
    : args[0] switch
    {
        "measure" => Modes.Measure(args[1..]),
        "selftest" => Modes.SelfTest(args[1..]),
        "watch" => Modes.Watch(args[1..]),
        "hold" => Modes.Hold(args[1..]),
        "hotkeys" => Modes.Hotkeys(),
        "setting" => Modes.Setting(args[1..]),
        _ => Modes.Usage(),
    };
