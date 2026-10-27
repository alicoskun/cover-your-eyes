using System.Management;
using System.Runtime.InteropServices;

namespace CoverYourEyes.Displays;

/// <summary>
/// Monitor facts from the root\wmi namespace. Monitors are matched across APIs by a "monitor key":
/// the PnP instance path, e.g. <c>DISPLAY\AUO333D\4&amp;34DF81AF&amp;0&amp;UID265988</c>.
/// </summary>
internal static class WmiMonitors
{
    private const string Scope = @"root\wmi";

    /// <summary>Monitor key → model name reported by the monitor itself.</summary>
    public static Dictionary<string, string> GetFriendlyNames()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var monitor in Query("SELECT InstanceName, UserFriendlyName FROM WmiMonitorID"))
        {
            using (monitor)
            {
                var name = Decode(monitor["UserFriendlyName"] as ushort[]);
                if (name.Length > 0)
                    names[KeyFromInstanceName((string)monitor["InstanceName"])] = name;
            }
        }
        return names;
    }

    /// <summary>Monitor key → WMI instance name, for panels whose backlight Windows controls directly (built-in laptop screens).</summary>
    public static Dictionary<string, string> GetPanelInstances()
    {
        var panels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var panel in Query("SELECT InstanceName FROM WmiMonitorBrightness WHERE Active = TRUE"))
        {
            using (panel)
            {
                var instanceName = (string)panel["InstanceName"];
                panels[KeyFromInstanceName(instanceName)] = instanceName;
            }
        }
        return panels;
    }

    /// <summary>Converts a device interface path (<c>\\?\DISPLAY#AUO333D#...#{guid}</c>) to a monitor key.</summary>
    public static string? KeyFromInterfacePath(string interfacePath)
    {
        var path = interfacePath.StartsWith(@"\\?\", StringComparison.Ordinal) ? interfacePath[4..] : interfacePath;
        var guidStart = path.IndexOf("#{", StringComparison.Ordinal);
        if (guidStart >= 0)
            path = path[..guidStart];
        return path.Length == 0 ? null : path.Replace('#', '\\').ToUpperInvariant();
    }

    public static string EscapeWql(string value) => value.Replace(@"\", @"\\").Replace("'", @"\'");

    // WMI instance names carry a "_0" style suffix that the interface path does not.
    private static string KeyFromInstanceName(string instanceName)
    {
        var underscore = instanceName.LastIndexOf('_');
        var hasIndexSuffix = underscore > 0 && underscore < instanceName.Length - 1 && instanceName[(underscore + 1)..].All(char.IsAsciiDigit);
        return (hasIndexSuffix ? instanceName[..underscore] : instanceName).ToUpperInvariant();
    }

    private static string Decode(ushort[]? chars) =>
        chars is null ? "" : new string(chars.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim();

    // Desktops without a built-in panel report WmiMonitorBrightness as "not supported"; treat that as no results.
    private static List<ManagementObject> Query(string wql)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(Scope, wql);
            return searcher.Get().Cast<ManagementObject>().ToList();
        }
        catch (Exception ex) when (ex is ManagementException or COMException)
        {
            return [];
        }
    }
}
