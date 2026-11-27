namespace ManageSecrets.Core.Passwords;

/// <summary>
/// Lista compacta de contraseñas y palabras muy usadas (globales y en español) para penalizar
/// contraseñas predecibles. No pretende ser exhaustiva; sirve como red de seguridad local y sin conexión.
/// </summary>
internal static class CommonPasswords
{
    public static readonly HashSet<string> Passwords = new(StringComparer.Ordinal)
    {
        "123456", "1234567", "12345678", "123456789", "1234567890", "12345", "1234", "123123", "111111", "000000",
        "654321", "666666", "121212", "112233", "123321", "159753", "147258369", "987654321", "11111111", "88888888",
        "password", "password1", "passw0rd", "p@ssw0rd", "qwerty", "qwerty123", "qwertyuiop", "asdfgh", "asdfghjkl",
        "zxcvbnm", "1q2w3e4r", "1qaz2wsx", "abc123", "abcd1234", "iloveyou", "admin", "admin123", "administrator",
        "root", "toor", "letmein", "welcome", "monkey", "dragon", "football", "baseball", "master", "superman",
        "batman", "trustno1", "sunshine", "princess", "shadow", "michael", "jennifer", "starwars", "whatever",
        "freedom", "hello", "secret", "login", "test", "test123", "guest", "changeme", "default", "access",
        "contraseña", "contrasena", "contraseña1", "contrasena1", "clave", "clave123", "micontraseña", "micontrasena",
        "hola", "hola123", "holamundo", "teamo", "tequiero", "amor", "amorcito", "miamor", "corazon", "princesa",
        "mexico", "méxico", "mexico123", "america", "chivas", "cruzazul", "pumas", "tigres", "rayados", "barcelona",
        "realmadrid", "futbol", "familia", "dios", "diosesamor", "jesus", "jesucristo", "maria", "guadalupe",
        "estrella", "angel", "angelito", "bebe", "mama", "papa", "perro", "gato", "sol", "luna", "secreto",
        "usuario", "prueba", "cambiar", "cambiame", "bienvenido", "bienvenida", "abcdef", "abcdefg", "qwe123",
        "tabasco", "villahermosa", "chocolate", "mariposa", "carlos", "alejandro", "daniel", "fernando", "sebastian",
    };

    /// <summary>Palabras (4+ letras) que, contenidas en una contraseña, la hacen más adivinable.</summary>
    public static readonly string[] Words = Passwords
        .Where(p => p.Length >= 4 && p.All(char.IsLetter))
        .Concat(
        [
            "pass", "word", "admin", "user", "love", "amor", "casa", "hogar", "vida", "feliz", "trabajo", "banco",
            "correo", "email", "gmail", "hotmail", "outlook", "facebook", "google", "apple", "windows", "netflix",
            "spotify", "amazon", "mercado", "libre", "verano", "invierno", "enero", "febrero", "marzo", "abril",
            "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre", "lunes", "martes",
            "viernes", "sabado", "domingo", "negro", "blanco", "rojo", "azul", "verde", "amarillo", "dragon",
        ])
        .Distinct(StringComparer.Ordinal)
        .OrderByDescending(w => w.Length)
        .ToArray();

    public static readonly string[] KeyboardRows =
    [
        "qwertyuiop", "asdfghjklñ", "asdfghjkl", "zxcvbnm", "1234567890", "qazwsxedc", "1qaz2wsx3edc",
    ];
}
