using System.Collections.ObjectModel;

namespace DataSimulator.Core.Models;

public sealed class SimulatorProfile
{
    public int Version { get; set; } = 1;

    public ObservableCollection<DeviceSettings> Devices { get; set; } = [];
}
