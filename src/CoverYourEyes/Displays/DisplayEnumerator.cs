using System.Runtime.InteropServices;
using CoverYourEyes.Native;

namespace CoverYourEyes.Displays;

/// <summary>Finds every connected display, ordered left to right, with unique labels. Slow (DDC/CI round-trips); call off the UI thread.</summary>
internal static class DisplayEnumerator
{
    private const string BuiltInLabel = "Built-in display";
    private const string FallbackLabel = "Display";

    public static IReadOnlyList<Display> Enumerate()
    {
        var friendlyNames = WmiMonitors.GetFriendlyNames();
        var panels = WmiMonitors.GetPanelInstances();
        var found = new List<(NativeMethods.RECT Bounds, string Name, IBrightnessDevice? Device)>();

        foreach (var hMonitor in GetMonitorHandles())
        {
            var info = new NativeMethods.MONITORINFOEX { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFOEX>() };
            if (!NativeMethods.GetMonitorInfo(hMonitor, ref info))
                continue;

            // In "Duplicate" mode one HMONITOR spans several physical displays; both lists share the same order.
            var keys = GetMonitorKeys(info.szDevice);
            var handles = GetPhysicalMonitorHandles(hMonitor);

            for (var i = 0; i < Math.Max(keys.Count, handles.Count); i++)
            {
                var key = i < keys.Count ? keys[i] : null;
                IntPtr? handle = i < handles.Count ? handles[i] : null;

                IBrightnessDevice? device;
                string name;
                if (key is not null && panels.TryGetValue(key, out var panelInstance))
                {
                    device = new WmiPanelDevice(panelInstance);
                    name = BuiltInLabel;
                }
                else
                {
                    device = handle is { } h ? DdcDevice.TryOpen(h) : null;
                    name = (key is not null ? friendlyNames.GetValueOrDefault(key) : null) ?? FallbackLabel;
                }

                if (handle is { } unused && device is not DdcDevice)
                    NativeMethods.DestroyPhysicalMonitor(unused);

                found.Add((info.rcMonitor, name, device));
            }
        }

        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        return found
            .OrderBy(d => d.Bounds.Left)
            .ThenBy(d => d.Bounds.Top)
            .Select(d =>
            {
                var occurrence = seen[d.Name] = seen.GetValueOrDefault(d.Name) + 1;
                var label = occurrence == 1 ? d.Name : $"{d.Name} ({occurrence})";
                return new Display(label, d.Device, TryRead(d.Device));
            })
            .ToList();
    }

    private static int? TryRead(IBrightnessDevice? device)
    {
        try
        {
            return device?.Read();
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static List<IntPtr> GetMonitorHandles()
    {
        var handles = new List<IntPtr>();
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr _, ref NativeMethods.RECT _, IntPtr _) =>
        {
            handles.Add(hMonitor);
            return true;
        }, IntPtr.Zero);
        return handles;
    }

    private static List<string> GetMonitorKeys(string adapterDeviceName)
    {
        var keys = new List<string>();
        var device = new NativeMethods.DISPLAY_DEVICE { cb = Marshal.SizeOf<NativeMethods.DISPLAY_DEVICE>() };
        for (uint i = 0; NativeMethods.EnumDisplayDevices(adapterDeviceName, i, ref device, NativeMethods.EDD_GET_DEVICE_INTERFACE_NAME); i++)
        {
            if ((device.StateFlags & NativeMethods.DISPLAY_DEVICE_ACTIVE) != 0 && WmiMonitors.KeyFromInterfacePath(device.DeviceID) is { } key)
                keys.Add(key);
            device.cb = Marshal.SizeOf<NativeMethods.DISPLAY_DEVICE>();
        }
        return keys;
    }

    private static List<IntPtr> GetPhysicalMonitorHandles(IntPtr hMonitor)
    {
        if (!NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0)
            return [];

        var monitors = new NativeMethods.PHYSICAL_MONITOR[count];
        return NativeMethods.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, monitors)
            ? monitors.Select(m => m.hPhysicalMonitor).ToList()
            : [];
    }
}
