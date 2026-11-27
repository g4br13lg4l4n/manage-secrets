using ManageSecrets.Core.Models;

namespace ManageSecrets.App.Services;

public sealed record CategoryInfo(EntryCategory Category, string Label, string ShortLabel, string Glyph);

/// <summary>Metadatos visuales de las categorías (glifos de Segoe Fluent Icons / MDL2 Assets).</summary>
public static class Categories
{
    public static readonly IReadOnlyList<CategoryInfo> All =
    [
        new(EntryCategory.Web, "Sitios web", "Sitio web", ""),
        new(EntryCategory.App, "Aplicaciones", "Aplicación", ""),
        new(EntryCategory.Email, "Correo", "Correo", ""),
        new(EntryCategory.Finance, "Bancos y finanzas", "Finanzas", ""),
        new(EntryCategory.Network, "Wi-Fi y redes", "Wi-Fi / Red", ""),
        new(EntryCategory.Development, "Desarrollo", "Desarrollo", ""),
        new(EntryCategory.Other, "Otros", "Otro", ""),
    ];

    public static CategoryInfo Get(EntryCategory category) =>
        All.FirstOrDefault(c => c.Category == category) ?? All[^1];
}
