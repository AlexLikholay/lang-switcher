using System.Globalization;
using UiaSpike;

// Throwaway spike of ticket 016 (README.md): UI Automation measured as the platform worker would use it.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

return args.Length == 0
    ? Modes.Usage()
    : args[0] switch
    {
        "measure" => Modes.Measure(args[1..]),
        "selftest" => Modes.SelfTest(),
        "hang" => Modes.Hang(),
        "hang-host" => HangHost.Run(),
        _ => Modes.Usage(),
    };
