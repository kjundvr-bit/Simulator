namespace DataSimulator.Core.Models;

public sealed class SonarSettings
{
    private int _soundings = 512;

    public SonarOutputMode OutputMode { get; set; } = SonarOutputMode.Auto;

    public int Soundings
    {
        get => _soundings;
        set
        {
            if (value is not (256 or 512 or 1024))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Soundings must be 256, 512, or 1024.");
            }

            _soundings = value;
        }
    }

    public double SwathAngleDeg { get; set; } = 120;

    public double NadirDepthM { get; set; } = 25;

    public void ValidateConfiguration()
    {
        if (Soundings is not (256 or 512 or 1024))
        {
            throw new InvalidOperationException("Sonar soundings must be 256, 512, or 1024.");
        }

        if (SwathAngleDeg <= 0 || SwathAngleDeg > 170)
        {
            throw new InvalidOperationException("Sonar swath angle must be between 0 and 170 degrees.");
        }

        if (NadirDepthM <= 0)
        {
            throw new InvalidOperationException("Sonar nadir depth must be greater than 0 meters.");
        }
    }
}
