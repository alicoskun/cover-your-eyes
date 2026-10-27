using System.ComponentModel;
using System.Runtime.CompilerServices;
using CoverYourEyes.Displays;

namespace CoverYourEyes.Flyout;

internal sealed class DisplayViewModel(Display display) : INotifyPropertyChanged
{
    private double _brightness = display.LastKnownBrightness ?? 0;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Label => display.Label;

    public bool IsSupported => display.IsSupported;

    /// <summary>Bound to the slider; every user change is sent to the display.</summary>
    public double Brightness
    {
        get => _brightness;
        set
        {
            if (value == _brightness)
                return;
            _brightness = value;
            OnPropertyChanged();
            display.RequestBrightness((int)Math.Round(value));
        }
    }

    /// <summary>Pulls the hardware value, e.g. after it was changed with the monitor's own buttons, without echoing it back as a write.</summary>
    public async Task ReloadAsync()
    {
        if (await display.ReadBrightnessAsync() is not { } percent)
            return;
        _brightness = percent;
        OnPropertyChanged(nameof(Brightness));
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
