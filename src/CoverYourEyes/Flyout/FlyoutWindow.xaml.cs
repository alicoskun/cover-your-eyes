using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using CoverYourEyes.Native;

namespace CoverYourEyes.Flyout;

/// <summary>Volume-flyout style popup: sits above the tray, disappears when focus leaves it.</summary>
public partial class FlyoutWindow : Window
{
    private const double EdgeMargin = 12;
    private const int WheelStep = 5;
    private static readonly TimeSpan ReopenGuard = TimeSpan.FromMilliseconds(300);

    private DateTime _hiddenAt = DateTime.MinValue;
    private NativeMethods.RECT _anchorWork;
    private NativeMethods.RECT _anchorMonitor;
    private bool _allowClose;

    public FlyoutWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) =>
        {
            if (IsVisible)
                PositionOnAnchor();
        };
    }

    /// <summary>
    /// Clicking the tray icon while open first deactivates (and hides) the flyout, then delivers the click.
    /// This lets the caller treat that click as "close" instead of reopening immediately.
    /// </summary>
    public bool WasJustHidden => DateTime.UtcNow - _hiddenAt < ReopenGuard;

    public void ShowNearCursor()
    {
        NativeMethods.GetCursorPos(out var cursor);
        var info = new NativeMethods.MONITORINFOEX { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFOEX>() };
        NativeMethods.GetMonitorInfo(NativeMethods.MonitorFromPoint(cursor, NativeMethods.MONITOR_DEFAULTTONEAREST), ref info);
        _anchorWork = info.rcWork;
        _anchorMonitor = info.rcMonitor;

        // Show invisibly, move onto the target monitor so WPF applies that monitor's DPI, then measure and place.
        Opacity = 0;
        Show();
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, _anchorWork.Left, _anchorWork.Top, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        UpdateLayout();
        PositionOnAnchor();
        Opacity = 1;

        Activate();
        FocusFirstSlider();
    }

    public void CloseForExit()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;

        // Keep it out of Alt+Tab.
        var exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle | NativeMethods.WS_EX_TOOLWINDOW);

        // Rounded corners on Windows 11; Windows 10 ignores this and keeps square flyouts, like its own.
        var corner = NativeMethods.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        HideFlyout();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            HideFlyout();
            e.Handled = true;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_allowClose)
            return;
        e.Cancel = true;
        HideFlyout();
    }

    private void HideFlyout()
    {
        if (!IsVisible)
            return;
        Hide();
        _hiddenAt = DateTime.UtcNow;
    }

    // Bottom-right of the work area, or the corner next to the taskbar when it is docked top or left.
    private void PositionOnAnchor()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.GetWindowRect(hwnd, out var window);
        var margin = (int)Math.Round(EdgeMargin * VisualTreeHelper.GetDpi(this).DpiScaleX);

        var x = _anchorWork.Right - window.Width - margin;
        var y = _anchorWork.Bottom - window.Height - margin;
        if (_anchorWork.Top > _anchorMonitor.Top)
            y = _anchorWork.Top + margin;
        else if (_anchorWork.Left > _anchorMonitor.Left)
            x = _anchorWork.Left + margin;

        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    private void FocusFirstSlider()
    {
        var slider = FindDescendants<Slider>(this).FirstOrDefault(s => s.IsEnabled);
        slider?.Focus();
    }

    private void Slider_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not Slider { IsEnabled: true } slider)
            return;
        slider.Value = Math.Clamp(slider.Value + Math.Sign(e.Delta) * WheelStep, slider.Minimum, slider.Maximum);
        e.Handled = true;
    }

    private static IEnumerable<T> FindDescendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
                yield return match;
            foreach (var descendant in FindDescendants<T>(child))
                yield return descendant;
        }
    }
}
