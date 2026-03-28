using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CyclerControlPanel.Models;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace CyclerControlPanel.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private SerialConnectionService _serialConnection = new();
    [ObservableProperty]
    private bool _isConnected = false;
    private StreamWriter? _file;

    private PlotControlViewModel CreateDefaultPlotVM() => new()
    {
        XAxes =
        [
            new DateTimeAxis(TimeSpan.FromSeconds(1), timestamp => timestamp.ToString("HH:mm:ss"))
            {
                AnimationsSpeed = TimeSpan.FromMilliseconds(0),
                SeparatorsPaint = new SolidColorPaint(SKColors.White),
                LabelsPaint = new SolidColorPaint(SKColors.White),
                NamePaint = new SolidColorPaint(SKColors.White),
                TicksPaint = new SolidColorPaint(SKColors.White)
            }
        ],
        YAxes =
        [
            new Axis
            {
                LabelsPaint = new SolidColorPaint(SKColors.White)
            }
        ]
    };
    
    public MainWindowViewModel()
    {
        if(!Directory.Exists("./Data"))
            Directory.CreateDirectory("./Data");
        _serialConnection.Connected += () =>
        {
            _file = new StreamWriter(File.OpenWrite($"./Data/Cycler-{DateTime.Now:dd-MM-yyyy HH-mm-ss}.csv"));
            _file.WriteLine("Timestamp,Voltage,TargetVoltage,Current,Power,Resistance,Temperature,TargetTemperature");
            _previousWriteTime = DateTime.Now;
            Dispatcher.UIThread.Invoke(() =>
            {
                IsLoading = false;
                IsConnected = true;
                ConnectionStatus = "Подключено";
                ConnectionStatusForeground = IndicatorColorEnabled;
            });
        };
        _serialConnection.Disconnected += () =>
        {
            _file?.Dispose();
            Dispatcher.UIThread.Invoke(() =>
            {
                IsConnected = false;
                ConnectionStatus = "Отключено";
                ConnectionStatusForeground = IndicatorColorDisabled;
            });
        };
        _serialConnection.DataReceived += async msg =>
        {
            if(ReceivedMessages.Count > 1000)
                ReceivedMessages.RemoveAt(0);
            ReceivedMessages.Add(new Message(DateTime.Now.ToString("HH:mm:ss"), msg));
            if (msg.StartsWith('!'))
                Dispatcher.UIThread.Invoke(() => ParseData(msg.AsSpan(1)));
        };
        _voltagePlotVM = CreateDefaultPlotVM();
        _voltagePlotVM.AddSeries("Voltage",  new LineSeries<DateTimePoint>
        {
            Name = "Напряжение",
            Values = new ObservableCollection<DateTimePoint>(),
            Fill = null
        });
        _voltagePlotVM.AddSeries("TargetVoltage",  new LineSeries<DateTimePoint>
        {
            Name = "Цель напряжения",
            Values = new ObservableCollection<DateTimePoint>(),
            Fill = null
        });
        
        _currentPlotVM = CreateDefaultPlotVM();
        _currentPlotVM.AddSeries("Current",  new LineSeries<DateTimePoint>
        {
            Name = "Ток",
            Values = new ObservableCollection<DateTimePoint>(),
            Fill = null
        });
        
        _resistancePlotVM = CreateDefaultPlotVM();
        _resistancePlotVM.AddSeries("Resistance",  new LineSeries<DateTimePoint>
        {
            Name = "Сопротивление",
            Values = new ObservableCollection<DateTimePoint>(),
            Fill = null
        });
        
        _temperaturePlotVM = CreateDefaultPlotVM();
        _temperaturePlotVM.AddSeries("Temperature", new LineSeries<DateTimePoint>
        {
            Name = "Температура",
            Values = new ObservableCollection<DateTimePoint>(),
            Fill = null
        });
        _temperaturePlotVM.AddSeries("TargetTemperature", new LineSeries<DateTimePoint>
        {
            Name = "Цель температуры",
            Values = new ObservableCollection<DateTimePoint>(),
            Fill = null
        });
    }
    
    [ObservableProperty] private ObservableCollection<string> _ports = [];
    [ObservableProperty] private string? _selectedPort;
    
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _connectionStatus = "Отключено";
    private static SolidColorBrush IndicatorColorEnabled = new (new Color(255, 51, 217, 178)); // Green
    private static SolidColorBrush IndicatorColorDisabled = new (new Color(255, 255, 82, 82)); // Red
    [ObservableProperty] private SolidColorBrush _connectionStatusForeground = IndicatorColorDisabled;

    [ObservableProperty] private PlotControlViewModel _voltagePlotVM;
    [ObservableProperty] private PlotControlViewModel _currentPlotVM;
    [ObservableProperty] private PlotControlViewModel _resistancePlotVM;
    [ObservableProperty] private PlotControlViewModel _temperaturePlotVM;
    
    public ObservableCollection<Message> ReceivedMessages { get; set; } = [];

    private DateTime _previousWriteTime;
    private void AppendDataToFile(DataPack dataPack)
    {
        if (DateTime.Now - _previousWriteTime < TimeSpan.FromSeconds(5))
            return;
        var line = string.Create(CultureInfo.InvariantCulture,
            $"{dataPack.Timestamp},{dataPack.Voltage},{dataPack.TargetVoltage},{dataPack.Current},{dataPack.Power},{dataPack.Resistance},{dataPack.Temperature},{dataPack.TargetTemperature}");
        _file.WriteLine(line);
        _file.Flush();
        _previousWriteTime = DateTime.Now;
    }

    private IEnumerable<(string, float)> GetMessageParts(string message)
    {
        foreach (var part in message.Split(' '))
        {
            var parts = part.Split(':');
            var name = parts[0];
            var value = float.Parse(parts[1], CultureInfo.InvariantCulture);
            yield return (name, value);
        }
    }

    private void ParseData(ReadOnlySpan<char> msg)
    {
        var typeSeparatorIndex = msg.IndexOf(' ');
        var type = msg[.. typeSeparatorIndex];
        typeSeparatorIndex++;
        msg = msg[typeSeparatorIndex  ..];
        switch (type)
        {
            case "sync":
                foreach (var (name, value) in GetMessageParts(msg.ToString()))
                {
                    switch (name)
                    {
                        case "P":
                            PCof = value;
                            break;
                        case "I":
                            ICof = value;
                            break;
                        case "D":
                            DCof = value;
                            break;
                        case "TargetTemperature":
                            TargetTemperature = value;
                            break;
                    }
                }
                break;
            case "info":
                var now = DateTime.Now;
                var dataPack = new DataPack{Timestamp = now};
                foreach (var (name, value) in GetMessageParts(msg.ToString()))
                {
                    switch (name)
                    {
                        case "Voltage":
                            dataPack.Voltage = value;
                            _voltagePlotVM.AddPoint(name.ToString(), new DateTimePoint(now, value));
                            break;
                        case "TargetVoltage":
                            dataPack.TargetVoltage = value;
                            _voltagePlotVM.AddPoint(name.ToString(), new DateTimePoint(now, value));
                            break;
                        case "Current":
                            dataPack.Current = value;
                            _currentPlotVM.AddPoint(name.ToString(), new DateTimePoint(now, value));
                            break;
                        case "Temperature":
                            dataPack.Temperature = value;
                            _temperaturePlotVM.AddPoint(name.ToString(), new DateTimePoint(now, value));
                            break;
                        case "TargetTemperature":
                            dataPack.TargetTemperature = value;
                            _temperaturePlotVM.AddPoint(name.ToString(), new DateTimePoint(now, value));
                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(name));
                    }
                }
                if (dataPack.Current != 0)
                {
                    dataPack.Resistance = dataPack.Voltage / dataPack.Current;
                    _resistancePlotVM.AddPoint("Resistance", new DateTimePoint(now, dataPack.Resistance));
                }
                dataPack.Power = dataPack.Current * dataPack.Voltage;
                AppendDataToFile(dataPack);
                break;
        }
    }
    
    public void UpdatePortList()
    {
        Ports.Clear();
        var ports = SerialPort.GetPortNames().ToHashSet(); // Transform to set to remove duplicates
        foreach(var port in ports)
            Ports.Add(port);
    }

    partial void OnSelectedPortChanged(string? value)
    {
        if (value is null)
        {
            Dispatcher.UIThread.Post(() => {
                IsLoading = false;
            });
            _serialConnection.Stop();
        }
        else
        {
            Dispatcher.UIThread.Invoke(() =>
            {
                IsLoading = true;
            });
            _serialConnection.StartNew(value);
        }
    }

    [ObservableProperty] private float _pCof;
    [ObservableProperty] private float _iCof;
    [ObservableProperty] private float _dCof;

    partial void OnPCofChanged(float value)
    {
        _serialConnection.SendMessage(string.Create(CultureInfo.InvariantCulture, $"P:{PCof}"));
    }
    
    partial void OnICofChanged(float value)
    {
        _serialConnection.SendMessage(string.Create(CultureInfo.InvariantCulture, $"I:{ICof}"));
    }
    
    partial void OnDCofChanged(float value)
    {
        _serialConnection.SendMessage(string.Create(CultureInfo.InvariantCulture, $"D:{DCof}"));
    }

    [ObservableProperty] private float _targetTemperature;

    partial void OnTargetTemperatureChanged(float value)
    {
        _serialConnection.SendMessage(string.Create(CultureInfo.InvariantCulture, $"TargetTemperature:{TargetTemperature}"));
    }

    [RelayCommand]
    private void Sync()
    {
        _serialConnection.SendMessage("Sync");
    }
}