namespace ManageSecrets.Core.Passwords;

/// <summary>
/// Requisitos de la contraseña maestra. Es lo único que protege la bóveda ante un ataque sin conexión,
/// por eso se exige longitud y fortaleza estimada, no reglas de composición arbitrarias.
/// </summary>
public static class MasterPasswordPolicy
{
    public const int MinLength = 12;
    public const StrengthLevel MinStrength = StrengthLevel.Strong;

    public static bool HasMinLength(string? password) => (password?.Length ?? 0) >= MinLength;

    public static bool IsStrongEnough(string? password) =>
        PasswordStrengthEstimator.Evaluate(password).Level >= MinStrength;

    public static IReadOnlyList<string> GetViolations(string? password)
    {
        var violations = new List<string>();
        if (!HasMinLength(password))
            violations.Add($"La contraseña maestra debe tener al menos {MinLength} caracteres.");
        if (!IsStrongEnough(password))
            violations.Add("La contraseña maestra debe ser al menos «Fuerte». Prueba con una frase de varias palabras.");
        return violations;
    }
}
