namespace DataSimulator.App.Runtime;

public sealed class TimeSynchronization
{
    public DateTime LastZdaUtc { get; private set; }

    public DateTime NextZdaUtc { get; private set; }

    public TimeSynchronization(DateTime currentUtc)
    {
        LastZdaUtc = TruncateToSecond(currentUtc);
        NextZdaUtc = LastZdaUtc.AddSeconds(1);
    }

    public DateTime GetInterpolatedUtc(DateTime currentUtc)
    {
        return LastZdaUtc + (currentUtc - LastZdaUtc);
    }

    public bool ShouldEmitZda(DateTime currentUtc)
    {
        return currentUtc >= NextZdaUtc;
    }

    public DateTime AdvanceZdaAnchor(DateTime currentUtc)
    {
        LastZdaUtc = TruncateToSecond(currentUtc);
        NextZdaUtc = LastZdaUtc.AddSeconds(1);
        return LastZdaUtc;
    }

    private static DateTime TruncateToSecond(DateTime value)
    {
        return new DateTime(value.Year, value.Month, value.Day, value.Hour, value.Minute, value.Second, value.Kind);
    }
}
