using System.Text.Json;
using System.Text.Json.Serialization;

namespace ManageSecrets.Core.Vault;

internal static class VaultJson
{
    public static readonly JsonSerializerOptions Payload = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = false,
    };

    public static readonly JsonSerializerOptions Envelope = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };
}
