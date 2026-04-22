using System.Text.Json;
using System.IO;
using DataSimulator.Core.Models;

namespace DataSimulator.App.Runtime;

public static class ProfileStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static async Task SaveAsync(string filePath, SimulatorProfile profile, CancellationToken cancellationToken = default)
    {
        await using var stream = File.Create(filePath);
        await JsonSerializer.SerializeAsync(stream, profile, JsonOptions, cancellationToken);
    }

    public static async Task<SimulatorProfile> LoadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        await using var stream = File.OpenRead(filePath);
        var profile = await JsonSerializer.DeserializeAsync<SimulatorProfile>(stream, JsonOptions, cancellationToken);
        return profile ?? new SimulatorProfile();
    }
}
