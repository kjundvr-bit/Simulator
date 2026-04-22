namespace DataSimulator.App.Runtime;

public interface ISonarDatagramSource : IDisposable
{
    string Description { get; }
    IReadOnlyList<byte[]> GetNextDatagrams(DateTime simulatedUtc, DateTime lastZdaUtc);
}