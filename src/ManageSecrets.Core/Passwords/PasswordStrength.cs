using System.Text.RegularExpressions;

namespace ManageSecrets.Core.Passwords;

public enum StrengthLevel
{
    VeryWeak = 0,
    Weak = 1,
    Fair = 2,
    Strong = 3,
    VeryStrong = 4,
}

public sealed record StrengthResult(StrengthLevel Level, double EntropyBits, IReadOnlyList<string> Warnings)
{
    public static readonly StrengthResult Empty = new(StrengthLevel.VeryWeak, 0, []);

    /// <summary>Para contraseñas generadas al azar, cuya entropía se conoce con exactitud.</summary>
    public static StrengthResult FromEntropy(double bits) =>
        bits <= 0 ? Empty : new(PasswordStrengthEstimator.LevelFromEntropy(bits), Math.Round(bits, 1), []);

    public bool IsEmpty => EntropyBits <= 0;

    public int Score => (int)Level;

    public string Label => Level switch
    {
        StrengthLevel.VeryWeak => "Muy débil",
        StrengthLevel.Weak => "Débil",
        StrengthLevel.Fair => "Aceptable",
        StrengthLevel.Strong => "Fuerte",
        _ => "Muy fuerte",
    };
}

/// <summary>
/// Estimador local de fortaleza. Parte de la entropía teórica (longitud × log2 del alfabeto) y la reduce
/// por patrones que los atacantes prueban primero: contraseñas comunes, palabras, años, secuencias,
/// repeticiones y filas del teclado. Es conservador a propósito.
/// </summary>
public static partial class PasswordStrengthEstimator
{
    private const int MaxAnalyzedLength = 128;

    [GeneratedRegex(@"(19[5-9]\d|20[0-4]\d)")]
    private static partial Regex YearRegex();

    public static StrengthResult Evaluate(string? password)
    {
        if (string.IsNullOrEmpty(password)) return StrengthResult.Empty;

        var text = password.Length > MaxAnalyzedLength ? password[..MaxAnalyzedLength] : password;
        var lower = text.ToLowerInvariant();
        var warnings = new List<string>();

        // 1) Contraseñas comunes y sus variantes con adornos ("Password123!").
        var core = TrimDecorations(lower);
        if (CommonPasswords.Passwords.Contains(lower) ||
            (core.Length >= 4 && CommonPasswords.Passwords.Contains(core) && text.Length - core.Length <= 4))
        {
            warnings.Add("Es una contraseña muy común (o una variante); está en las listas que prueban los atacantes.");
            return new StrengthResult(StrengthLevel.VeryWeak, Math.Min(8 + (text.Length - core.Length) * 3.3, 20), warnings);
        }

        // 2) Aporte por carácter.
        var classes = AnalyzeClasses(text, out var poolSize);
        var bitsPerChar = Math.Log2(Math.Max(poolSize, 2));
        var contribution = Enumerable.Repeat(bitsPerChar, text.Length).ToArray();

        bool repeated = false, sequence = false, keyboard = false, word = false, year = false;

        for (var i = 2; i < lower.Length; i++)
        {
            if (lower[i] == lower[i - 1] && lower[i - 1] == lower[i - 2])
            {
                contribution[i] = Math.Min(contribution[i], 1);
                repeated = true;
                continue;
            }

            int d1 = lower[i - 1] - lower[i - 2], d2 = lower[i] - lower[i - 1];
            var sameKind = (char.IsLetter(lower[i]) && char.IsLetter(lower[i - 1]) && char.IsLetter(lower[i - 2])) ||
                           (char.IsDigit(lower[i]) && char.IsDigit(lower[i - 1]) && char.IsDigit(lower[i - 2]));
            if (sameKind && d1 == d2 && Math.Abs(d1) == 1)
            {
                contribution[i] = Math.Min(contribution[i], 1.5);
                sequence = true;
            }
        }

        // Filas del teclado (4+ caracteres seguidos, en cualquier dirección).
        foreach (var row in CommonPasswords.KeyboardRows)
        {
            var reversed = new string(row.Reverse().ToArray());
            for (var start = 0; start <= lower.Length - 4; start++)
            {
                for (var len = Math.Min(row.Length, lower.Length - start); len >= 4; len--)
                {
                    var fragment = lower.Substring(start, len);
                    if (row.Contains(fragment, StringComparison.Ordinal) || reversed.Contains(fragment, StringComparison.Ordinal))
                    {
                        for (var k = start; k < start + len; k++) contribution[k] = Math.Min(contribution[k], 1.5);
                        keyboard = true;
                        break;
                    }
                }
            }
        }

        // Palabras comunes: toda la palabra vale ~log2(tamaño del diccionario).
        var wordBits = Math.Log2(CommonPasswords.Words.Length);
        foreach (var w in CommonPasswords.Words)
        {
            var index = lower.IndexOf(w, StringComparison.Ordinal);
            while (index >= 0)
            {
                contribution[index] = Math.Min(contribution[index], wordBits);
                for (var k = index + 1; k < index + w.Length; k++) contribution[k] = 0;
                word = true;
                index = lower.IndexOf(w, index + w.Length, StringComparison.Ordinal);
            }
        }

        // Años (1950–2049): ~7 bits en total.
        foreach (Match m in YearRegex().Matches(lower))
        {
            contribution[m.Index] = Math.Min(contribution[m.Index], 7);
            for (var k = m.Index + 1; k < m.Index + m.Length; k++) contribution[k] = 0;
            year = true;
        }

        var entropy = contribution.Sum();

        // 3) Avisos legibles.
        if (text.Length < 8) warnings.Add("Es muy corta: usa al menos 12 caracteres.");
        else if (text.Length < 12) warnings.Add("Hazla más larga (12 caracteres o más).");
        if (classes == CharClasses.Digit) warnings.Add("Solo contiene números.");
        if (word) warnings.Add("Contiene palabras comunes, fáciles de adivinar.");
        if (year) warnings.Add("Contiene un año; los atacantes los prueban primero.");
        if (sequence) warnings.Add("Evita secuencias como «abc» o «123».");
        if (keyboard) warnings.Add("Evita patrones de teclado como «qwerty».");
        if (repeated) warnings.Add("Evita repetir el mismo carácter varias veces.");
        if (CountClasses(classes) < 3 && text.Length < 16)
            warnings.Add("Combina mayúsculas, minúsculas, números y símbolos, o usa una frase más larga.");

        var level = LevelFromEntropy(entropy);
        if (text.Length < 8 && level > StrengthLevel.Weak) level = StrengthLevel.Weak;

        return new StrengthResult(level, Math.Round(entropy, 1), warnings);
    }

    public static StrengthLevel LevelFromEntropy(double bits) => bits switch
    {
        < 28 => StrengthLevel.VeryWeak,
        < 40 => StrengthLevel.Weak,
        < 60 => StrengthLevel.Fair,
        < 80 => StrengthLevel.Strong,
        _ => StrengthLevel.VeryStrong,
    };

    [Flags]
    private enum CharClasses
    {
        None = 0,
        Lower = 1,
        Upper = 2,
        Digit = 4,
        Symbol = 8,
        Other = 16,
    }

    private static CharClasses AnalyzeClasses(string text, out int poolSize)
    {
        var classes = CharClasses.None;
        foreach (var c in text)
        {
            if (c is >= 'a' and <= 'z') classes |= CharClasses.Lower;
            else if (c is >= 'A' and <= 'Z') classes |= CharClasses.Upper;
            else if (c is >= '0' and <= '9') classes |= CharClasses.Digit;
            else if (c < 128) classes |= CharClasses.Symbol;
            else classes |= CharClasses.Other;
        }

        poolSize = 0;
        if (classes.HasFlag(CharClasses.Lower)) poolSize += 26;
        if (classes.HasFlag(CharClasses.Upper)) poolSize += 26;
        if (classes.HasFlag(CharClasses.Digit)) poolSize += 10;
        if (classes.HasFlag(CharClasses.Symbol)) poolSize += 33;
        if (classes.HasFlag(CharClasses.Other)) poolSize += 40;
        return classes;
    }

    private static int CountClasses(CharClasses classes)
    {
        var count = 0;
        foreach (var flag in new[] { CharClasses.Lower, CharClasses.Upper, CharClasses.Digit, CharClasses.Symbol, CharClasses.Other })
            if (classes.HasFlag(flag)) count++;
        return count;
    }

    private static string TrimDecorations(string lower)
    {
        var start = 0;
        var end = lower.Length;
        while (start < end && !char.IsLetter(lower[start])) start++;
        while (end > start && !char.IsLetter(lower[end - 1])) end--;
        return lower[start..end];
    }
}
