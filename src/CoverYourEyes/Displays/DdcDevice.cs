using CoverYourEyes.Native;

namespace CoverYourEyes.Displays;

/// <summary>External monitor controlled over DDC/CI. Owns the physical monitor handle.</summary>
internal sealed class DdcDevice : IBrightnessDevice
{
    private readonly IntPtr _handle;
    private readonly uint _min;
    private readonly uint _max;

    private DdcDevice(IntPtr handle, uint min, uint max)
    {
        _handle = handle;
        _min = min;
        _max = max;
    }

    /// <summary>Takes ownership of <paramref name="handle"/> only when the monitor answers DDC/CI brightness queries.</summary>
    public static DdcDevice? TryOpen(IntPtr handle) =>
        TryGetBrightness(handle, out var min, out _, out var max) && max > min
            ? new DdcDevice(handle, min, max)
            : null;

    public int Read()
    {
        if (!TryGetBrightness(_handle, out _, out var current, out _))
            throw new IOException("DDC/CI brightness read failed.");
        return (int)Math.Round((Math.Clamp(current, _min, _max) - _min) * 100.0 / (_max - _min));
    }

    public void Write(int percent)
    {
        var raw = _min + (uint)Math.Round((_max - _min) * Math.Clamp(percent, 0, 100) / 100.0);
        if (!NativeMethods.SetMonitorBrightness(_handle, raw))
            throw new IOException("DDC/CI brightness write failed.");
    }

    public void Dispose() => NativeMethods.DestroyPhysicalMonitor(_handle);

    // Many monitors drop the occasional DDC/CI reply, so give each query one retry.
    private static bool TryGetBrightness(IntPtr handle, out uint min, out uint current, out uint max) =>
        NativeMethods.GetMonitorBrightness(handle, out min, out current, out max)
        || NativeMethods.GetMonitorBrightness(handle, out min, out current, out max);
}
