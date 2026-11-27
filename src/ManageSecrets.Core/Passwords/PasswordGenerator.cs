using System.Security.Cryptography;

namespace ManageSecrets.Core.Passwords;

public sealed class PasswordGeneratorOptions
{
    public const string DefaultSymbols = "!@#$%^&*()-_=+[]{};:,.<>?/~";

    public int Length { get; set; } = 20;
    public bool IncludeLowercase { get; set; } = true;
    public bool IncludeUppercase { get; set; } = true;
    public bool IncludeDigits { get; set; } = true;
    public bool IncludeSymbols { get; set; } = true;
    public bool ExcludeAmbiguous { get; set; }
    public int MinDigits { get; set; } = 1;
    public int MinSymbols { get; set; } = 1;
    public string SymbolSet { get; set; } = DefaultSymbols;
    public string ExcludedCharacters { get; set; } = "";

    public PasswordGeneratorOptions Clone() => (PasswordGeneratorOptions)MemberwiseClone();
}

/// <summary>
/// Generador con CSPRNG del sistema (RandomNumberGenerator.GetInt32, sin sesgo de módulo).
/// Garantiza los mínimos por tipo de carácter y mezcla el resultado con Fisher–Yates.
/// </summary>
public static class PasswordGenerator
{
    public const int MinLength = 4;
    public const int MaxLength = 128;
    public const int MaxMinimumPerClass = 20;

    public const string Lowercase = "abcdefghijklmnopqrstuvwxyz";
    public const string Uppercase = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    public const string Digits = "0123456789";
    /// <summary>Caracteres que se confunden visualmente (0/O/o, 1/I/l/|) y comillas.</summary>
    public const string AmbiguousCharacters = "0Oo1Il|`'\"";

    private sealed record Pool(string Name, string Characters, int Minimum);

    /// <summary>Devuelve un mensaje de error en español o null si las opciones son válidas.</summary>
    public static string? Validate(PasswordGeneratorOptions options)
    {
        if (options.Length < MinLength || options.Length > MaxLength)
            return $"La longitud debe estar entre {MinLength} y {MaxLength}.";
        if (!options.IncludeLowercase && !options.IncludeUppercase && !options.IncludeDigits && !options.IncludeSymbols)
            return "Selecciona al menos un tipo de carácter.";
        if (options.MinDigits < 0 || options.MinDigits > MaxMinimumPerClass || options.MinSymbols < 0 || options.MinSymbols > MaxMinimumPerClass)
            return $"Los mínimos deben estar entre 0 y {MaxMinimumPerClass}.";

        var pools = BuildPools(options, out var poolError);
        if (poolError is not null) return poolError;

        var required = pools.Sum(p => p.Minimum);
        if (required > options.Length)
            return $"Los mínimos requieren {required} caracteres, pero la longitud es {options.Length}.";

        return null;
    }

    public static string Generate(PasswordGeneratorOptions options)
    {
        var error = Validate(options);
        if (error is not null) throw new ArgumentException(error, nameof(options));

        var pools = BuildPools(options, out _);
        var alphabet = string.Concat(pools.Select(p => p.Characters));
        var buffer = new char[options.Length];
        try
        {
            var index = 0;
            foreach (var pool in pools)
            {
                for (var i = 0; i < pool.Minimum; i++)
                    buffer[index++] = pool.Characters[RandomNumberGenerator.GetInt32(pool.Characters.Length)];
            }

            while (index < buffer.Length)
                buffer[index++] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];

            Shuffle(buffer);
            return new string(buffer);
        }
        finally
        {
            Array.Clear(buffer);
        }
    }

    /// <summary>Entropía aproximada en bits: longitud × log2(tamaño del alfabeto).</summary>
    public static double EstimateEntropyBits(PasswordGeneratorOptions options)
    {
        if (Validate(options) is not null) return 0;
        var pools = BuildPools(options, out _);
        var alphabetSize = pools.Sum(p => p.Characters.Length);
        return alphabetSize <= 1 ? 0 : options.Length * Math.Log2(alphabetSize);
    }

    public static string SanitizeSymbols(string? symbols)
    {
        if (string.IsNullOrEmpty(symbols)) return "";
        return new string(symbols
            .Where(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c) && !char.IsControl(c))
            .Distinct()
            .ToArray());
    }

    private static List<Pool> BuildPools(PasswordGeneratorOptions options, out string? error)
    {
        error = null;
        var excluded = new HashSet<char>(options.ExcludedCharacters ?? "");
        if (options.ExcludeAmbiguous)
            excluded.UnionWith(AmbiguousCharacters);

        var pools = new List<Pool>();
        var candidates = new (bool Enabled, string Name, string Characters, int Minimum)[]
        {
            (options.IncludeLowercase, "minúsculas", Lowercase, 1),
            (options.IncludeUppercase, "mayúsculas", Uppercase, 1),
            (options.IncludeDigits, "números", Digits, options.MinDigits),
            (options.IncludeSymbols, "símbolos", SanitizeSymbols(options.SymbolSet), options.MinSymbols),
        };

        foreach (var candidate in candidates)
        {
            if (!candidate.Enabled) continue;
            var filtered = new string(candidate.Characters.Where(c => !excluded.Contains(c)).Distinct().ToArray());
            if (filtered.Length == 0)
            {
                error = $"Excluiste todos los caracteres de tipo «{candidate.Name}».";
                return pools;
            }
            pools.Add(new Pool(candidate.Name, filtered, candidate.Minimum));
        }

        // Evita contar dos veces un carácter que aparezca en dos grupos (p. ej. símbolos personalizados).
        var seen = new HashSet<char>();
        for (var i = 0; i < pools.Count; i++)
        {
            var unique = new string(pools[i].Characters.Where(seen.Add).ToArray());
            if (unique.Length == 0)
            {
                error ??= $"El grupo «{pools[i].Name}» no aporta caracteres nuevos.";
                continue;
            }
            pools[i] = pools[i] with { Characters = unique };
        }

        return pools;
    }

    private static void Shuffle(char[] buffer)
    {
        for (var i = buffer.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (buffer[i], buffer[j]) = (buffer[j], buffer[i]);
        }
    }
}
