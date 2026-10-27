using System.Management;
using System.Runtime.InteropServices;

namespace CoverYourEyes.Displays;

/// <summary>Built-in laptop panel, controlled through Windows' own brightness interface.</summary>
internal sealed class WmiPanelDevice(string instanceName) : IBrightnessDevice
{
    private readonly string _filter = $"InstanceName = '{WmiMonitors.EscapeWql(instanceName)}'";

    public int Read() => Invoke(() =>
    {
        using var searcher = new ManagementObjectSearcher(@"root\wmi", $"SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE {_filter}");
        foreach (ManagementObject panel in searcher.Get())
        {
            using (panel)
                return (int)(byte)panel["CurrentBrightness"];
        }
        throw new IOException("Built-in panel not found.");
    });

    public void Write(int percent) => Invoke(() =>
    {
        using var searcher = new ManagementObjectSearcher(@"root\wmi", $"SELECT * FROM WmiMonitorBrightnessMethods WHERE {_filter}");
        foreach (ManagementObject methods in searcher.Get())
        {
            using (methods)
                methods.InvokeMethod("WmiSetBrightness", [(uint)1, (byte)Math.Clamp(percent, 0, 100)]);
        }
        return 0;
    });

    public void Dispose()
    {
    }

    private static T Invoke<T>(Func<T> wmiCall)
    {
        try
        {
            return wmiCall();
        }
        catch (Exception ex) when (ex is ManagementException or COMException)
        {
            throw new IOException("Built-in panel brightness call failed.", ex);
        }
    }
}
