using System;

namespace CyclerControlPanel.Models;

public class DataPack
{
    public DateTime Timestamp { get; set; }
    public float Voltage { get; set; }
    public float TargetVoltage { get; set; }
    public float Current { get; set; }
    public float Power { get; set; }
    public float Resistance { get; set; }
    public float Temperature { get; set; }
    public float TargetTemperature { get; set; }
}