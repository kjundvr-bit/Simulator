namespace DataSimulator.Core.Models;

public readonly record struct SimulatorState(
    DateTime UtcTime,
    double LatitudeDeg,
    double LongitudeDeg,
    double EllipsoidHeightM,
    double HeadingDegTrue,
    double PitchDeg,
    double RollDeg,
    double HeaveM,
    double SwayAccelMs2,
    double HeaveAccelMs2
);
