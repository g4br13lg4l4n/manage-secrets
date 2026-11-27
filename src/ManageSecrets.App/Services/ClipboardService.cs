using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace ManageSecrets.App.Services;

/// <summary>
/// Copia secretos al portapapeles marcándolos para que Windows NO los guarde en el historial (Win+V)
/// ni los sincronice con la nube, y los borra automáticamente tras unos segundos (como KeePassXC/Bitwarden).
/// </summary>
public sealed class ClipboardService : IDisposable
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private string? _lastSecret;
    private int _remainingSeconds;

    public ClipboardService()
    {
        _timer.Tick += OnTick;
    }

    /// <summary>Segundos restantes antes de limpiar (0 = nada pendiente).</summary>
    public event EventHandler<int>? CountdownChanged;

    public bool CopySecret(string text, int clearAfterSeconds)
    {
        if (string.IsNullOrEmpty(text)) return false;

        var data = new DataObject();
        data.SetText(text, TextDataFormat.UnicodeText);
        // Formatos documentados por Microsoft para excluir contenido del historial y del portapapeles en la nube.
        data.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(BitConverter.GetBytes(0)));
        data.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(0)));
        data.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)));

        if (!TryClipboard(() => Clipboard.SetDataObject(data, copy: true))) return false;

        _lastSecret = text;
        if (clearAfterSeconds > 0)
        {
            _remainingSeconds = clearAfterSeconds;
            _timer.Start();
        }
        else
        {
            _remainingSeconds = 0;
            _timer.Stop();
        }
        CountdownChanged?.Invoke(this, _remainingSeconds);
        return true;
    }

    /// <summary>Limpia el portapapeles solo si todavía contiene lo que copió esta app.</summary>
    public void ClearIfOwned()
    {
        _timer.Stop();
        _remainingSeconds = 0;
        if (_lastSecret is not null)
        {
            var secret = _lastSecret;
            TryClipboard(() =>
            {
                if (Clipboard.ContainsText() && Clipboard.GetText() == secret)
                    Clipboard.Clear();
            });
            _lastSecret = null;
        }
        CountdownChanged?.Invoke(this, 0);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _remainingSeconds--;
        if (_remainingSeconds <= 0)
            ClearIfOwned();
        else
            CountdownChanged?.Invoke(this, _remainingSeconds);
    }

    /// <summary>El portapapeles puede estar ocupado por otra app; se reintenta brevemente.</summary>
    private static bool TryClipboard(Action action)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                action();
                return true;
            }
            catch (ExternalException)
            {
                Thread.Sleep(40);
            }
        }
        return false;
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTick;
    }
}
