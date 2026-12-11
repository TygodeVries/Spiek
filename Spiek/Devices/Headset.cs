using Spiek.UI;
using Spiek.Utils;
using System.Diagnostics;

namespace Spiek.Devices;

public abstract class Headset
{
    public abstract string GetUniqueAddress();

    public DeviceState State { get; private set; }
    public void SetDeviceState(DeviceState newState)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Log($"changed state {State} -> {newState}.");
        Console.ForegroundColor = ConsoleColor.White;

        State = newState;
        OnDeviceStateChange?.Invoke();
    }
    public event Action? OnDeviceStateChange;
    public event Action<Process>? OnCastStarted;
    public void RunCastStarted(Process process)
    {
        OnCastStarted?.Invoke(process);
    }

    public abstract Task<string> GetDeviceSerial();
    public abstract void Connect();
    public abstract Task StartVideoStream();
    public abstract Task<bool> IsScreenEnabled();
    public abstract Task Shutdown();

    public event Action? OnDisconnect;

    public abstract void StopVideoStream();
    public abstract bool IsCasting();
    public void Disconnect()
    {
        Log("Device Disconnected.");
        if (State != DeviceState.Disconnected)
        {
            SetDeviceState(DeviceState.Disconnected);
            OnDisconnect?.Invoke();
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("[ERR] Device was already disconnected.");
            Console.ForegroundColor = ConsoleColor.White;
        }

        MainForm.GetInstance().Invoke(() =>
        {
            MainForm.GetInstance().RecalculateLayout();
        });
    }

    public abstract Task<int> GetBatteryLevel();
    public Color lastKnownColor;
    public string lastKnownName;
    public async Task<DeviceInfo> GetDeviceInfo()
    {
        string serial = await GetDeviceSerial();

        DeviceInfo? info = Settings.Instance.Devices.FirstOrDefault((o) =>
        {
            return o.DeviceId == serial;
        });

        if (info == null)
        {
            info = new DeviceInfo()
            {
                DeviceId = serial,
                HexColor = "#FF0000",
                Name = "Unnamed"
            };
        }

        lastKnownColor = ColorTranslator.FromHtml(info.HexColor);
        lastKnownName = info.Name;
        return info;
    }

    public void Log(string msg)
    {
        Console.WriteLine($"{GetUniqueAddress()} -> {msg}");
    }
}

public enum DeviceState
{
    Disconnected,
    Connecting,
    Error,
    Connected
}