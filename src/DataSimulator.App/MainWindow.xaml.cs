using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DataSimulator.App.Runtime;
using DataSimulator.App.ViewModels;
using DataSimulator.Core.Models;
using Microsoft.Win32;

namespace DataSimulator.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly SimulationRuntime _runtime;
    private StreamSettings? _selectedStreamForPreview;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = new MainViewModel();
        _viewModel.SelectedDevice = _viewModel.Devices.FirstOrDefault();
        DataContext = _viewModel;

        _runtime = new SimulationRuntime(_viewModel.Devices, AppendLog);
        AppendLog("Application initialized.");
    }

    private void OnAddDeviceClick(object sender, RoutedEventArgs e)
    {
        _viewModel.AddDevice();
        AppendLog($"Added {_viewModel.SelectedDevice?.Name}.");
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        try
        {
            CommitPendingEditorValues();
            LogSelectedDeviceConfiguration();
            await _runtime.StartAsync();
            _viewModel.Status = "Running";
        }
        catch (Exception ex)
        {
            AppendLog($"Start failed: {ex.Message}");
            _viewModel.Status = "Error";
        }
    }

    private async void OnStopClick(object sender, RoutedEventArgs e)
    {
        await _runtime.StopAsync();
        _viewModel.Status = "Stopped";
    }

    private async void OnSaveProfileClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = "json",
            FileName = "simulator-profile.json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            await ProfileStorage.SaveAsync(dialog.FileName, _viewModel.BuildProfile());
            AppendLog($"Profile saved: {dialog.FileName}");
        }
        catch (Exception ex)
        {
            AppendLog($"Profile save failed: {ex.Message}");
        }
    }

    private async void OnLoadProfileClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = "json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var profile = await ProfileStorage.LoadAsync(dialog.FileName);
            _viewModel.LoadProfile(profile);
            AppendLog($"Profile loaded: {dialog.FileName}");
        }
        catch (Exception ex)
        {
            AppendLog($"Profile load failed: {ex.Message}");
        }
    }

    protected override async void OnClosed(EventArgs e)
    {
        SetSelectedStreamForPreview(null);
        await _runtime.DisposeAsync();
        base.OnClosed(e);
    }

    private void AppendLog(string message)
    {
        Dispatcher.Invoke(() =>
        {
            LogTextBox.AppendText($"{DateTime.Now:HH:mm:ss}  {message}{Environment.NewLine}");
            LogTextBox.ScrollToEnd();
        });
    }

    private void OnStreamSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (sender is System.Windows.Controls.DataGrid grid && grid.SelectedItem is StreamSettings selected)
        {
            SetSelectedStreamForPreview(selected);
        }
    }

    private void OnSelectedStreamPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(StreamSettings.LastMessagePreview) or nameof(StreamSettings.LastEmissionSummary) or nameof(StreamSettings.TransportStatus))
        {
            UpdatePreviewDisplay();
        }
    }

    private void OnApplySerialPresetToSelectedStreamClick(object sender, RoutedEventArgs e)
    {
        if (!TryGetSerialPreset(out var simulatorPort, out var peerPort, out var baudRate))
        {
            AppendLog("Serial preset could not be applied because the pair or baud is invalid.");
            return;
        }

        if (_selectedStreamForPreview is null)
        {
            AppendLog("Select a stream before applying a serial preset.");
            return;
        }

        ApplySerialPreset(_selectedStreamForPreview, simulatorPort, peerPort, baudRate, "selected stream");
    }

    private void OnApplySerialPresetToNavigationClick(object sender, RoutedEventArgs e)
    {
        if (!TryGetSerialPreset(out var simulatorPort, out var peerPort, out var baudRate))
        {
            AppendLog("Serial preset could not be applied because the pair or baud is invalid.");
            return;
        }

        var navigationStream = _viewModel.SelectedDevice?.Streams.FirstOrDefault(stream => stream.MessageType == MessageType.GgaHdt);
        if (navigationStream is null)
        {
            AppendLog("The selected device does not have a navigation stream.");
            return;
        }

        ApplySerialPreset(navigationStream, simulatorPort, peerPort, baudRate, "navigation stream");
        SetSelectedStreamForPreview(navigationStream);
    }

    private void UpdatePreviewDisplay()
    {
        Dispatcher.Invoke(() =>
        {
            if (_selectedStreamForPreview is null)
            {
                PreviewTextBox.Clear();
                PreviewSummaryTextBlock.Text = "No stream selected.";
                return;
            }

            PreviewSummaryTextBlock.Text = BuildPreviewSummary(_selectedStreamForPreview);
            PreviewTextBox.Text = _selectedStreamForPreview.LastMessagePreview;
            PreviewTextBox.ScrollToEnd();
        });
    }

    private static string BuildPreviewSummary(StreamSettings stream)
    {
        if (!string.IsNullOrWhiteSpace(stream.LastEmissionSummary))
        {
            return stream.LastEmissionSummary;
        }

        if (stream.TransportStatus.StartsWith("Error:", StringComparison.OrdinalIgnoreCase))
        {
            return stream.TransportStatus;
        }

        return $"Waiting for {stream.Name} to emit data ({stream.TransportStatus}).";
    }

    private void CommitPendingEditorValues()
    {
        if (FindName("LogTextBox") is TextBox logTextBox)
        {
            logTextBox.Focus();
        }

        CommitBindingsRecursive(this);
    }

    private static void CommitBindingsRecursive(DependencyObject parent)
    {
        if (parent is TextBox textBox)
        {
            textBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        }
        else if (parent is ComboBox comboBox)
        {
            comboBox.GetBindingExpression(ComboBox.SelectedItemProperty)?.UpdateSource();
            comboBox.GetBindingExpression(ComboBox.SelectedValueProperty)?.UpdateSource();
            comboBox.GetBindingExpression(ComboBox.TextProperty)?.UpdateSource();
        }
        else if (parent is DataGrid dataGrid)
        {
            dataGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            dataGrid.CommitEdit(DataGridEditingUnit.Row, true);
        }

        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            CommitBindingsRecursive(System.Windows.Media.VisualTreeHelper.GetChild(parent, i));
        }
    }

    private void LogSelectedDeviceConfiguration()
    {
        if (_viewModel.SelectedDevice is not { } device)
        {
            return;
        }

        AppendLog(
            $"Starting {device.Name}: lat={device.StartLatitudeDeg:0.#######}, lon={device.StartLongitudeDeg:0.#######}, ellipsoid={device.EllipsoidHeightM:0.###} m, oscillation={device.HeightOscillationM:0.###} m, heading={device.HeadingDegTrue:0.###} deg, speed={device.SpeedKnots:0.###} kn, TSS1={device.Tss1Status}");
    }

    private void SetSelectedStreamForPreview(StreamSettings? stream)
    {
        if (_selectedStreamForPreview is not null)
        {
            _selectedStreamForPreview.PropertyChanged -= OnSelectedStreamPropertyChanged;
        }

        _selectedStreamForPreview = stream;

        if (_selectedStreamForPreview is not null)
        {
            _selectedStreamForPreview.PropertyChanged += OnSelectedStreamPropertyChanged;
        }

        UpdatePreviewDisplay();
    }

    private bool TryGetSerialPreset(out string simulatorPort, out string peerPort, out int baudRate)
    {
        simulatorPort = string.Empty;
        peerPort = string.Empty;
        baudRate = 0;

        if (SerialPairPresetComboBox.SelectedItem is not System.Windows.Controls.ComboBoxItem pairItem || pairItem.Tag is not string pairValue)
        {
            return false;
        }

        var ports = pairValue.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (ports.Length != 2)
        {
            return false;
        }

        if (!int.TryParse(SerialBaudPresetComboBox.Text, out baudRate))
        {
            return false;
        }

        simulatorPort = ports[0];
        peerPort = ports[1];
        return true;
    }

    private void ApplySerialPreset(StreamSettings stream, string simulatorPort, string peerPort, int baudRate, string targetDescription)
    {
        stream.TransportType = TransportType.Serial;
        stream.SerialPortName = simulatorPort;
        stream.BaudRate = baudRate;
        SerialPresetHintTextBlock.Text = $"Simulator uses {simulatorPort}; connect the other software to {peerPort} at {baudRate} baud, 8N1, no flow control.";
        AppendLog($"Applied serial preset to {targetDescription}: simulator={simulatorPort}, peer={peerPort}, baud={baudRate}.");
        UpdatePreviewDisplay();
    }

}