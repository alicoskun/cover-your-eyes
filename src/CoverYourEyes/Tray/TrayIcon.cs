using System.Drawing;
using System.Drawing.Drawing2D;
using CoverYourEyes.Native;
using CoverYourEyes.Shell;
using Forms = System.Windows.Forms;

namespace CoverYourEyes.Tray;

/// <summary>Sun icon in the notification area: left-click opens the flyout, right-click shows the menu.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private IntPtr _iconHandle;

    public TrayIcon()
    {
        var startWithWindows = new Forms.ToolStripMenuItem("Start with Windows") { CheckOnClick = true };
        startWithWindows.Click += (_, _) => AutoStart.SetEnabled(startWithWindows.Checked);

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(startWithWindows);
        menu.Items.Add("Refresh displays", null, (_, _) => RefreshRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));
        menu.Opening += (_, _) => startWithWindows.Checked = AutoStart.IsEnabled();

        _notifyIcon = new Forms.NotifyIcon { Text = "Brightness", ContextMenuStrip = menu };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                OpenRequested?.Invoke(this, EventArgs.Empty);
        };

        UpdateIcon();
        _notifyIcon.Visible = true;
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? RefreshRequested;

    public event EventHandler? ExitRequested;

    /// <summary>Redraws the icon in black or white to contrast with the current taskbar.</summary>
    public void UpdateIcon()
    {
        var previous = _iconHandle;
        using (var icon = CreateSunIcon(Theme.IsTaskbarLight() ? Color.Black : Color.White, out _iconHandle))
            _notifyIcon.Icon = icon;
        if (previous != IntPtr.Zero)
            NativeMethods.DestroyIcon(previous);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        if (_iconHandle != IntPtr.Zero)
            NativeMethods.DestroyIcon(_iconHandle);
    }

    private static Icon CreateSunIcon(Color color, out IntPtr handle)
    {
        var size = Forms.SystemInformation.SmallIconSize.Width;
        using var bitmap = new Bitmap(size, size);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var center = size / 2f;

            using var brush = new SolidBrush(color);
            var core = size * 0.2f;
            graphics.FillEllipse(brush, center - core, center - core, core * 2, core * 2);

            using var pen = new Pen(color, Math.Max(1f, size * 0.09f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            for (var i = 0; i < 8; i++)
            {
                var angle = i * Math.PI / 4;
                float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
                graphics.DrawLine(pen,
                    center + dx * size * 0.32f, center + dy * size * 0.32f,
                    center + dx * size * 0.45f, center + dy * size * 0.45f);
            }
        }

        // Icon.FromHandle does not take ownership; the caller destroys the handle.
        handle = bitmap.GetHicon();
        return Icon.FromHandle(handle);
    }
}
