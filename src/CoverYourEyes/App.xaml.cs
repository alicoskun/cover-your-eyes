using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CoverYourEyes.Displays;
using CoverYourEyes.Flyout;
using CoverYourEyes.Shell;
using CoverYourEyes.Tray;
using Microsoft.Win32;

namespace CoverYourEyes;

public partial class App : Application
{
    // Freshly plugged monitors need a moment before they answer DDC/CI, and Windows fires several change events per plug.
    private static readonly TimeSpan DisplayChangeSettle = TimeSpan.FromSeconds(1.5);

    private readonly ObservableCollection<DisplayViewModel> _viewModels = [];
    private IReadOnlyList<Display> _displays = [];
    private int _refreshGeneration;
    private Mutex? _singleInstance;
    private TrayIcon? _tray;
    private FlyoutWindow? _flyout;
    private DispatcherTimer? _displayChangeTimer;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(initiallyOwned: true, @"Local\CoverYourEyes", out var isFirstInstance);
        if (!isFirstInstance)
        {
            Shutdown();
            return;
        }

        Theme.Apply(Resources);
        _flyout = new FlyoutWindow { DataContext = _viewModels };

        _tray = new TrayIcon();
        _tray.OpenRequested += (_, _) => ToggleFlyout();
        _tray.RefreshRequested += (_, _) => _ = RefreshDisplaysAsync();
        _tray.ExitRequested += (_, _) => ExitApp();

        _displayChangeTimer = new DispatcherTimer { Interval = DisplayChangeSettle };
        _displayChangeTimer.Tick += (_, _) =>
        {
            _displayChangeTimer.Stop();
            _ = RefreshDisplaysAsync();
        };
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        _ = RefreshDisplaysAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _tray?.Dispose();
        foreach (var display in _displays)
            display.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private void ToggleFlyout()
    {
        if (_flyout is null || _flyout.IsVisible || _flyout.WasJustHidden)
            return;

        _flyout.ShowNearCursor();
        foreach (var viewModel in _viewModels)
            _ = viewModel.ReloadAsync();
    }

    private async Task RefreshDisplaysAsync()
    {
        var generation = ++_refreshGeneration;
        var displays = await Task.Run(DisplayEnumerator.Enumerate);

        // A newer refresh started while this one was talking to the monitors.
        if (generation != _refreshGeneration)
        {
            foreach (var display in displays)
                display.Dispose();
            return;
        }

        var previous = _displays;
        _displays = displays;
        _viewModels.Clear();
        foreach (var display in displays)
            _viewModels.Add(new DisplayViewModel(display));
        foreach (var display in previous)
            display.Dispose();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            _displayChangeTimer?.Stop();
            _displayChangeTimer?.Start();
        });

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle))
            return;
        Dispatcher.BeginInvoke(() =>
        {
            Theme.Apply(Resources);
            _tray?.UpdateIcon();
        });
    }

    private void ExitApp()
    {
        _flyout?.CloseForExit();
        Shutdown();
    }
}
