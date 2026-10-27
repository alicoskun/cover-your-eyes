using System.Diagnostics;

namespace CoverYourEyes.Displays;

/// <summary>One physical screen. A display without a device is an Unsupported display.</summary>
internal sealed class Display : IDisposable
{
    // DDC/CI monitors choke on bursts; this caps writes per display while a slider is dragged.
    private static readonly TimeSpan WriteInterval = TimeSpan.FromMilliseconds(100);

    private readonly IBrightnessDevice? _device;
    private readonly SemaphoreSlim _io = new(1, 1);
    private readonly Lock _gate = new();
    private int? _pendingWrite;
    private bool _draining;
    private int _writeGeneration;
    private bool _disposed;

    public Display(string label, IBrightnessDevice? device, int? brightness)
    {
        Label = label;
        _device = device;
        LastKnownBrightness = brightness;
    }

    public string Label { get; }

    public bool IsSupported => _device is not null;

    public int? LastKnownBrightness { get; private set; }

    /// <summary>Queues a brightness change. Rapid requests coalesce; the latest value is always the one that lands.</summary>
    public void RequestBrightness(int percent)
    {
        if (_device is null)
            return;

        lock (_gate)
        {
            _pendingWrite = percent;
            _writeGeneration++;
            if (_draining)
                return;
            _draining = true;
        }
        _ = Task.Run(DrainWritesAsync);
    }

    /// <summary>Reads the hardware value off the UI thread. Null when unsupported, unreadable, or overtaken by a newer write.</summary>
    public Task<int?> ReadBrightnessAsync() => Task.Run(ReadCoreAsync);

    public void Dispose()
    {
        lock (_gate)
            _disposed = true;

        _io.Wait();
        try
        {
            _device?.Dispose();
        }
        finally
        {
            _io.Release();
        }
    }

    private async Task DrainWritesAsync()
    {
        while (true)
        {
            int percent;
            lock (_gate)
            {
                if (_pendingWrite is null || _disposed)
                {
                    _pendingWrite = null;
                    _draining = false;
                    return;
                }
                percent = _pendingWrite.Value;
                _pendingWrite = null;
            }

            await _io.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!_disposed)
                {
                    _device!.Write(percent);
                    LastKnownBrightness = percent;
                }
            }
            catch (IOException ex)
            {
                Trace.WriteLine($"Brightness write failed for {Label}: {ex.Message}");
            }
            finally
            {
                _io.Release();
            }

            await Task.Delay(WriteInterval).ConfigureAwait(false);
        }
    }

    private async Task<int?> ReadCoreAsync()
    {
        if (_device is null)
            return null;

        int generation;
        lock (_gate)
            generation = _writeGeneration;

        int percent;
        await _io.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
                return null;
            percent = _device.Read();
        }
        catch (IOException ex)
        {
            Trace.WriteLine($"Brightness read failed for {Label}: {ex.Message}");
            return null;
        }
        finally
        {
            _io.Release();
        }

        lock (_gate)
        {
            if (generation != _writeGeneration)
                return null;
        }
        LastKnownBrightness = percent;
        return percent;
    }
}
