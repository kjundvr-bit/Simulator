namespace DataSimulator.Core.Models;

public sealed class MotionOutputRangeSettings
{
    public double RollRangeDeg { get; set; } = 90;
    public double PitchRangeDeg { get; set; } = 90;
    public double HeaveRangeM { get; set; } = 1;

    public void ValidateConfiguration()
    {
        if (RollRangeDeg < 0 || RollRangeDeg > 90)
        {
            throw new InvalidOperationException("Roll range must be between 0 and 90 degrees.");
        }

        if (PitchRangeDeg < 0 || PitchRangeDeg > 90)
        {
            throw new InvalidOperationException("Pitch range must be between 0 and 90 degrees.");
        }

        if (HeaveRangeM < 0 || HeaveRangeM > 1000)
        {
            throw new InvalidOperationException("Heave range must be between 0 and 1000 meters.");
        }
    }
}