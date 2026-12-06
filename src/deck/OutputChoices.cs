
using System;
using System.Collections.Generic;

internal static class OutputChoices
{
    internal static readonly Dictionary<string, string> Fixed = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        {"monitor-aorus", DeviceNames.MonitorOne},
        {"monitor-u27", DeviceNames.MonitorTwo},
        {"fifine-output", DeviceNames.MicrophoneHeadphoneJack},
        {"optical", DeviceNames.OpticalOutput}
    };
    private static readonly string[] Hardware =
        {@"USB\", @"HDAUDIO\", @"INTELAUDIO\", @"BTHENUM\", @"BTHLEDEVICE\", @"BTHA2DP\", @"PCI\"};

    internal static bool Same(string left, string right)
    {
        return String.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static bool Has(string value, string text)
    {
        return value.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool StereoAirPods(string name)
    {
        return Has(name, "AirPods") && !Has(name, "Hands-Free") && !Has(name, "Hands Free") &&
            !Has(name, "Manos libres") && !Has(name, "Auriculares con micrófono") && !Has(name, "Headset (");
    }

    internal static bool Physical(string name, string hardware)
    {
        if (String.IsNullOrWhiteSpace(name) || Has(name, "Voicemeeter") || Has(name, "Voicemod") ||
            Has(name, "Hands-Free") || Has(name, "Manos libres")) return false;
        foreach (string prefix in Hardware)
            if (hardware.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    internal static string Pinned(string action, List<string> available)
    {
        if (action == "airpods")
        {
            foreach (string name in available)
                if (StereoAirPods(name)) return name;
            return null;
        }
        string expected;
        if (!Fixed.TryGetValue(action, out expected)) return null;
        return available.Find(name => Same(name, expected));
    }

    internal static string Browse(List<string> available, string current, int movement)
    {
        if (available.Count == 0) return null;
        int index = available.FindIndex(name => Same(name, current));
        if (index < 0) return available[movement < 0 ? available.Count - 1 : 0];
        return available[(index + movement + available.Count) % available.Count];
    }

    internal static string ShortLabel(string name)
    {
        if (StereoAirPods(name)) return "AIRPODS";
        int detail = name.IndexOf(" (", StringComparison.Ordinal);
        string label = detail < 0 ? name : name.Substring(0, detail);
        if (Has(label, "auricular") || Has(label, "altavoces") || Has(label, "speaker") || Has(label, "headphone"))
            if (detail >= 0) label = name.Substring(detail + 2).TrimEnd(')');
        return label.Length <= 20 ? label.ToUpperInvariant() : label.Substring(0, 19).TrimEnd().ToUpperInvariant() + "…";
    }
}
