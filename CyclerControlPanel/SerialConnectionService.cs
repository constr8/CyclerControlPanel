using System;
using System.Diagnostics;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace CyclerControlPanel;

public class SerialConnectionService
{
    public string? PortName { get; private set; }
    public bool IsStarted { get; private set; }
    public event Func<string, Task>? DataReceived;
    public event Action<string>? DataSent;
    public event Action? Connected;
    public event Action? Disconnected;

    private const char EndChar = '\n';
    private const int BaudRate = 115200;
    private SerialPort? _serialPort;
    private Task? _serialPortHandlerTask;
    private Task? _messageProcessingTask;
    private CancellationTokenSource _cts = new();
    private CancellationToken _ct;
    private readonly Channel<string> _messageQueue = Channel.CreateUnbounded<string>();
    private readonly Lock _writeLock = new();
    private TimeSpan _inactivityTimeout = TimeSpan.FromSeconds(2);

    public void StartNew(string portName)
    {
        Stop();
        Start(portName);
    }

    public void Start(string portName)
    {
        if (IsStarted)
            return;
        PortName = portName;
        _cts = new CancellationTokenSource();
        _ct = _cts.Token;
        
        _serialPortHandlerTask = Task.Run(SerialPortHandlerTask, _ct);
        _messageProcessingTask = Task.Run(ProcessMessagesTask, _ct);
        IsStarted = true;
    }

    public void Stop()
    {
        if (!IsStarted)
            return;
        try
        {
            _cts.Cancel();
            //_messageProcessingTask?.Wait(_cts.Token);
            //_serialPortHandlerTask?.Wait(_cts.Token);
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }
        
        _serialPortHandlerTask = null;
        _messageProcessingTask = null;
        IsStarted = false;
    }

    private async Task ProcessMessagesTask()
    {
        try
        {
            await foreach (var message in _messageQueue.Reader.ReadAllAsync(_ct))
                if (DataReceived != null)
                    await DataReceived.Invoke(message);
        }
        catch (OperationCanceledException e)
        {
            Console.WriteLine("Message processing cancelled");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }
    }
    
    private async Task SerialPortHandlerTask()
    {
        var buffer = new StringBuilder();
        var lastActivity = DateTime.Now;
        while (!_cts.IsCancellationRequested)
        {
            // If port is closed - try to open it
            if (_serialPort is null || !_serialPort.IsOpen)
            {
                try
                {
                    _serialPort = new SerialPort(PortName)
                    {
                        DtrEnable = false,
                        RtsEnable = false,
                        Handshake = Handshake.None,
                        BaudRate = BaudRate,
                        Encoding = Encoding.UTF8
                    };
                    _serialPort.Open();
                    _serialPort.DiscardInBuffer();
                    _serialPort.DiscardOutBuffer();
                }
                catch (Exception e)
                {
                    Console.WriteLine(e);
                    _serialPort?.Dispose();
                    _serialPort = null;
                    await Task.Delay(1500, _ct);
                    continue;
                }
                Connected?.Invoke();
            }
            
            try
            {
                if (_serialPort.BytesToRead > 0)
                {
                    var incoming = _serialPort.ReadExisting();
                    lastActivity = DateTime.Now;
                    foreach (var c in incoming)
                    {
                        if (c == EndChar)
                        {
                            var message = buffer.ToString();
                            buffer.Clear();
                            await _messageQueue.Writer.WriteAsync(message, _ct);
                        }
                        else
                        {
                            buffer.Append(c);
                        }
                    }
                }
                else
                {
                    if (DateTime.Now - lastActivity > _inactivityTimeout && buffer.Length > 0)
                        buffer.Clear();
                    await Task.Delay(1, _ct);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                Disconnected?.Invoke();
            }
        }
        try
        {
            _serialPort?.Close();
        }
        finally
        {
            _serialPort?.Dispose();
            _serialPort = null;
        }
        Disconnected?.Invoke();
    }
    
    public void SendMessage(string message)
    {
        if (!IsStarted || _serialPort is null || !_serialPort.IsOpen)
            return;
        lock (_writeLock)
        {
            _serialPort.Write(message);
            _serialPort.Write(EndChar.ToString());
        }
        DataSent?.Invoke(message);
    }
}