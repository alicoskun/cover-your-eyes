using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace CoverYourEyes.Shell;

/// <summary>Follows the Windows system (taskbar) light/dark mode and accent colour, like the built-in flyouts.</summary>
internal static class Theme
{
    private static readonly Color DefaultAccent = Color.FromRgb(0x00, 0x78, 0xD4);

    public static bool IsTaskbarLight() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1;

    public static void Apply(ResourceDictionary resources)
    {
        var light = IsTaskbarLight();
        Set(resources, "FlyoutBackgroundBrush", light ? 0xF3F3F3 : 0x2B2B2B);
        Set(resources, "FlyoutBorderBrush", light ? 0xD5D5D5 : 0x404040);
        Set(resources, "PrimaryTextBrush", light ? 0x1A1A1A : 0xFFFFFF);
        Set(resources, "SecondaryTextBrush", light ? 0x5F5F5F : 0xA8A8A8);
        Set(resources, "TrackBrush", light ? 0x8A8A8A : 0x7A7A7A);
        Set(resources, "ThumbBrush", light ? 0xFFFFFF : 0x454545);
        resources["AccentBrush"] = Frozen(ReadAccent());
    }

    // Stored as ABGR.
    private static Color ReadAccent() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null) is int abgr
            ? Color.FromRgb((byte)abgr, (byte)(abgr >> 8), (byte)(abgr >> 16))
            : DefaultAccent;

    private static void Set(ResourceDictionary resources, string key, int rgb) =>
        resources[key] = Frozen(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
