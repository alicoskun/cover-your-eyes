namespace CoverYourEyes.Displays;

/// <summary>Hardware channel to one display's backlight. Calls are slow and blocking; failures throw <see cref="IOException"/>.</summary>
internal interface IBrightnessDevice : IDisposable
{
    /// <returns>Brightness as a percentage, 0–100.</returns>
    int Read();

    void Write(int percent);
}
