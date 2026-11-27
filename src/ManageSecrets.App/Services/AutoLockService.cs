using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ManageSecrets.App.Services;

/// <summary>
/// Solicita el bloqueo de la bóveda por inactividad del sistema, al bloquear Windows / cambiar de usuario
/// y al suspender el equipo.
/// </summary>
public sealed class AutoLockService : IDisposable
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private int _minutes;
    private bool _lockOnSessionLock;
    private bool _active;

    public AutoLockService()
    {
        _timer.Tick += OnTick;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    public event EventHandler? LockRequested;

    public void Configure(int idleMinutes, bool lockOnSessionLock)
    {
        _minutes = idleMinutes;
        _lockOnSessionLock = lockOnSessionLock;
        _active = true;
        if (idleMinutes > 0) _timer.Start();
        else _timer.Stop();
    }

    public void Stop()
    {
        _active = false;
        _timer.Stop();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (_active && _minutes > 0 && NativeMethods.GetSystemIdleTime() >= TimeSpan.FromMinutes(_minutes))
            RequestLock();
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (!_lockOnSessionLock) return;
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect)
            RequestLock();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend) RequestLock();
    }

    private void RequestLock()
    {
        // SystemEvents puede notificar desde otro hilo.
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            if (_active) LockRequested?.Invoke(this, EventArgs.Empty);
        });
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTick;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }
}
