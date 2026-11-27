using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ManageSecrets.App.Services;

/// <summary>
/// Preferencias NO sensibles fuera de la bóveda (solo el último usuario, si el usuario lo permite),
/// para poder rellenar la pantalla de inicio antes de desbloquear.
/// </summary>
public sealed class AppPreferences
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string? LastUsername { get; set; }

    public bool RememberUsername { get; set; } = true;

    [JsonIgnore]
    public string FilePath { get; private set; } = "";

    public static AppPreferences Load(string rootDirectory)
    {
        var path = Path.Combine(rootDirectory, "app.json");
        AppPreferences preferences;
        try
        {
            preferences = File.Exists(path)
                ? JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(path)) ?? new AppPreferences()
                : new AppPreferences();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            preferences = new AppPreferences();
        }

        preferences.FilePath = path;
        return preferences;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // No es crítico.
        }
    }
}
