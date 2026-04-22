using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using DataSimulator.Core.Models;

namespace DataSimulator.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private DeviceSettings? _selectedDevice;
    private string _status = "Stopped";

    public ObservableCollection<DeviceSettings> Devices { get; } =
    [
        new DeviceSettings { Name = "Device 1" }
    ];

    public MainViewModel()
    {
        foreach (var device in Devices)
        {
            device.NormalizeStreams();
        }
    }

    public DeviceSettings? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (_selectedDevice == value)
            {
                return;
            }

            _selectedDevice = value;
            OnPropertyChanged();
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            if (_status == value)
            {
                return;
            }

            _status = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public SimulatorProfile BuildProfile()
    {
        return new SimulatorProfile
        {
            Devices = new ObservableCollection<DeviceSettings>(Devices)
        };
    }

    public void LoadProfile(SimulatorProfile profile)
    {
        Devices.Clear();
        foreach (var device in profile.Devices)
        {
            if (device.Sonar is null)
            {
                device.Sonar = new SonarSettings();
            }

            device.NormalizeStreams();

            Devices.Add(device);
        }

        SelectedDevice = Devices.FirstOrDefault();
    }

    public void AddDevice()
    {
        var newDevice = new DeviceSettings
        {
            Name = $"Device {Devices.Count + 1}",
            StartLatitudeDeg = SelectedDevice?.StartLatitudeDeg ?? 0,
            StartLongitudeDeg = SelectedDevice?.StartLongitudeDeg ?? 0,
            HeadingDegTrue = SelectedDevice?.HeadingDegTrue ?? 0,
            SpeedKnots = SelectedDevice?.SpeedKnots ?? 0,
            EllipsoidHeightM = SelectedDevice?.EllipsoidHeightM ?? 0,
            HeightOscillationM = SelectedDevice?.HeightOscillationM ?? 0,
            Tss1Status = SelectedDevice?.Tss1Status ?? 'F',
            Sonar = new SonarSettings
            {
                OutputMode = SelectedDevice?.Sonar.OutputMode ?? SonarOutputMode.Auto,
                Soundings = SelectedDevice?.Sonar.Soundings ?? 512,
                SwathAngleDeg = SelectedDevice?.Sonar.SwathAngleDeg ?? 120,
                NadirDepthM = SelectedDevice?.Sonar.NadirDepthM ?? 25,
            }
        };

        newDevice.Streams = CreateUniqueStreams(SelectedDevice?.Streams, Devices);
        Devices.Add(newDevice);
        newDevice.NormalizeStreams();
        SelectedDevice = newDevice;
    }

    private static ObservableCollection<StreamSettings> CreateUniqueStreams(IEnumerable<StreamSettings>? sourceStreams, IEnumerable<DeviceSettings> existingDevices)
    {
        var existingPorts = existingDevices
            .SelectMany(device => device.Streams)
            .Where(stream => stream.TransportType != TransportType.Serial)
            .Select(stream => stream.Port)
            .ToHashSet();

        var templateStreams = sourceStreams?.ToList() ?? new DeviceSettings().Streams.ToList();
        var clonedStreams = new ObservableCollection<StreamSettings>();

        foreach (var stream in templateStreams)
        {
            var clone = new StreamSettings
            {
                Name = stream.Name,
                MessageType = stream.MessageType,
                TransportType = stream.TransportType,
                Enabled = stream.Enabled,
                Host = stream.Host,
                MulticastGroup = stream.MulticastGroup,
                Port = stream.TransportType == TransportType.Serial ? stream.Port : GetNextAvailablePort(stream.Port, existingPorts),
                SerialPortName = stream.SerialPortName,
                BaudRate = stream.BaudRate,
                UpdateRateHz = stream.UpdateRateHz,
            };

            if (clone.TransportType != TransportType.Serial)
            {
                existingPorts.Add(clone.Port);
            }

            clonedStreams.Add(clone);
        }

        return clonedStreams;
    }

    private static int GetNextAvailablePort(int requestedPort, ISet<int> existingPorts)
    {
        var candidate = requestedPort;
        while (existingPorts.Contains(candidate))
        {
            candidate++;
        }

        return candidate;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
