using DataSimulator.Core.Models;

namespace DataSimulator.Core.Simulation;

public sealed class DeviceSimulator
{
    private readonly DeviceSettings _settings;
    private double _latitudeDeg;
    private double _longitudeDeg;
    private DateTime? _startUtc;

    public DeviceSimulator(DeviceSettings settings)
    {
        _settings = settings;
        _latitudeDeg = settings.StartLatitudeDeg;
        _longitudeDeg = settings.StartLongitudeDeg;
    }

    public SimulatorState Advance(TimeSpan delta, DateTime currentUtc)
    {
        _startUtc ??= currentUtc;

        var t = (currentUtc - _startUtc.Value).TotalSeconds;

        var pitchDeg = 0.0;
        var rollDeg = 0.0;
        var heaveM = 0.0;
        var swayAccel = 0.0;
        var heaveAccel = 0.0;

        if (_settings.MotionMode == MotionMode.Sine)
        {
            var omega = 2.0 * Math.PI * _settings.MotionFrequencyHz;

            pitchDeg = _settings.PitchAmplitudeDeg * Math.Sin(omega * t);
            rollDeg = _settings.RollAmplitudeDeg * Math.Sin((omega * t) + (Math.PI / 2.0));
            heaveM = _settings.HeaveAmplitudeM * Math.Sin((omega * t) + Math.PI);

            // Simple synthetic acceleration model from sinusoid derivatives.
            swayAccel = 0.03835 * Math.Sin((omega * t) + 0.3);
            heaveAccel = (_settings.HeaveAmplitudeM * omega * omega) * Math.Sin((omega * t) + Math.PI);
        }

        var ellipsoid = _settings.EllipsoidHeightM + (_settings.HeightOscillationM * Math.Sin(2.0 * Math.PI * 0.1 * t));

        var state = new SimulatorState(
            currentUtc,
            _latitudeDeg,
            _longitudeDeg,
            ellipsoid,
            _settings.HeadingDegTrue,
            pitchDeg,
            rollDeg,
            heaveM,
            swayAccel,
            heaveAccel);

        var speedMs = _settings.SpeedKnots * 0.514444;
        var distance = speedMs * delta.TotalSeconds;

        (_latitudeDeg, _longitudeDeg) = GreatCircleNavigator.Step(
            _latitudeDeg,
            _longitudeDeg,
            _settings.HeadingDegTrue,
            distance);

        return state;
    }
}
