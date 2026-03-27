using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.Kernel;
using LiveChartsCore.SkiaSharpView;

namespace CyclerControlPanel.ViewModels;

public partial class PlotControlViewModel : ViewModelBase
{
    [ObservableProperty] private int _seriesCacheLimit = 5000;
    [ObservableProperty] private bool _keepRealTime = false;
    private Dictionary<string, ISeries> _seriesDict = new();
    public required Axis[] XAxes { get; set; }
    public required Axis[] YAxes { get; set; }
    public ObservableCollection<ISeries> Series { get; set; } = [];

    public void AddSeries(string name, ISeries series)
    {
        _seriesDict.Add(name, series);
        Series.Add(series);
    }
    
    public void RemoveSeries(string name)
    {
        var series = _seriesDict[name];
        _seriesDict.Remove(name);
        Series.Remove(series);
    }

    public void AddPoint<T>(string name, T point) where T: IChartEntity
    {
        if(!_seriesDict.ContainsKey(name))
            throw new KeyNotFoundException(name);
        var values = _seriesDict.FirstOrDefault(s => s.Key == name).Value.Values as ObservableCollection<T>
                     ?? throw new Exception("ISeries Values collection should be ObservableCollection<T>");
        values.Add(point);
        if(values.Count > SeriesCacheLimit)
            values.RemoveAt(0);
        if (KeepRealTime)
        {
            var visibleRange = XAxes[0].MaxLimit - XAxes[0].MinLimit;
            if (visibleRange is null)
                return;
            XAxes[0].MaxLimit = point.Coordinate.SecondaryValue;
            XAxes[0].MinLimit = point.Coordinate.SecondaryValue - visibleRange;
        }
    }
    
    [RelayCommand]
    private void ResetZoom()
    {
        foreach (var x in XAxes)
        {
            x.MinLimit = null;
            x.MaxLimit = null;
        }
        foreach (var y in YAxes)
        {
            y.MinLimit = null;
            y.MaxLimit = null;
        }
    }
}